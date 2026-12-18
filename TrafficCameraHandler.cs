using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Speaks the traffic camera window that camera_link_system and locate_vehicle open: its status text, the camera
    /// in use, the traffic lights and cars in the picture, and approach cues for a tracked vehicle. Only what the
    /// picture shows is read. Objects behind the camera, behind buildings or too far away to make out are left out.
    /// </summary>
    internal static class TrafficCameraHandler
    {
        /// <summary>A traffic light or car in the camera picture.</summary>
        private sealed class Sight
        {
            internal TrafficLightController Light;
            internal CarAI Car;
            internal float X;
            internal float Distance;
            internal bool Same(Sight other) => other != null && Light == other.Light && Car == other.Car;
        }

        // Farther away, a car or a traffic light is only a few pixels in the picture.
        private const float Range = 80f;
        // Cars this close to a junction's centre are in it or waiting at it. CarAI checks its light from 15 metres.
        private const float JunctionRadius = 15f;
        // Distances in metres to the tracked vehicle's next traffic light at which a cue is spoken.
        private static readonly int[] Marks = { 45, 30, 15 };
        // The game rewrites the status every frame while it tracks. A new value must hold this long to be spoken.
        private const float Settle = 0.4f;
        private const float CueInterval = 0.1f;
        private const float StoppedSpeed = 0.3f;

        private static AccessTools.FieldRef<CameraWindow, Camera> _camera;
        private static AccessTools.FieldRef<CameraWindow, CamPositions> _positions;
        private static AccessTools.FieldRef<CameraWindow, Transform> _target;
        private static AccessTools.FieldRef<CameraWindow, int> _index;
        private static AccessTools.FieldRef<CameraWindow, TMP_Text> _label;
        private static AccessTools.FieldRef<CameraWindow, bool> _tracking;
        private static AccessTools.FieldRef<CarAI, int> _routeIndex;
        private static AccessTools.FieldRef<CarAI, float> _speed;

        // The direction of travel each light controls, taken from the road's waypoints.
        private static readonly Dictionary<TrafficLightController, Vector3> Directions = new Dictionary<TrafficLightController, Vector3>();
        private static List<Sight> _sights = new List<Sight>();
        private static int _sight = -1;

        // What has been spoken for the open window. Only one traffic camera window exists at a time.
        private static CameraWindow _window;
        private static int _shownCamera;
        // Raw label text. The game sets the same text every frame, so comparing it costs little.
        private static string _status = "", _pending = "";
        private static float _pendingSince, _nextCue;
        private static bool _noise, _crash, _stopped;
        private static Waypoint _junction;
        private static float _junctionDistance;
        private static int _mark;
        private static bool? _green;

        /// <summary>Hooks the camera window's frame update, which drives the spoken status and cues.</summary>
        internal static void Register(HarmonyLib.Harmony harmony)
        {
            try
            {
                _positions = AccessTools.FieldRefAccess<CameraWindow, CamPositions>("camPositions");
                _target = AccessTools.FieldRefAccess<CameraWindow, Transform>("npc");
                _index = AccessTools.FieldRefAccess<CameraWindow, int>("indexCam");
                _label = AccessTools.FieldRefAccess<CameraWindow, TMP_Text>("labelInfoSearch");
                _tracking = AccessTools.FieldRefAccess<CameraWindow, bool>("autoTracking");
                _routeIndex = AccessTools.FieldRefAccess<CarAI, int>("routeIndex");
                _speed = AccessTools.FieldRefAccess<CarAI, float>("speed");
                harmony.Patch(AccessTools.Method(typeof(CameraWindow), "Update"),
                    postfix: new HarmonyMethod(typeof(TrafficCameraHandler), nameof(Watch)));
                _camera = AccessTools.FieldRefAccess<CameraWindow, Camera>("camTraffic");
            }
            catch (Exception ex)
            {
                _camera = null;
                MelonLogger.Error($"TrafficCameraHandler.Register failed: {ex.Message}");
            }
        }

        /// <summary>True for the traffic camera window once the hooks are in place.</summary>
        internal static bool Supports(Ventana window) => window is CameraWindow && _camera != null;

        /// <summary>T reads the tracked vehicle. The window has no text field, so the letter is free.</summary>
        internal static bool ExtraKey => !Main.AltHeld && !Main.ControlHeld && Input.GetKeyDown(KeyCode.T);

        #region Picture

        private static bool Focused(CameraWindow window) => DesktopHandler.FocusedWindow() == window;

        private static int CameraCount(CameraWindow window) => _positions(window)?.GetPosCameras()?.Count ?? 0;

        private static string RawStatus(CameraWindow window) =>
            window.panelLabelInfo != null && window.panelLabelInfo.activeInHierarchy ? _label(window)?.text ?? "" : "";

        private static string StatusText(CameraWindow window) =>
            window.panelLabelInfo != null && window.panelLabelInfo.activeInHierarchy ? WindowControls.Visible(_label(window)) : "";

        private static bool NoSignal(CameraWindow window) => window.noiseStatic != null && window.noiseStatic.activeInHierarchy;

        private static string NoSignalText(CameraWindow window)
        {
            string text = WindowControls.Visible(window.noiseStatic.GetComponentInChildren<TMP_Text>());
            return text.Length > 0 ? text : Loc.Get("traffic_no_signal");
        }

        // The game draws its marker over the tracked vehicle whenever it is inside the picture.
        private static bool Located(CameraWindow window) => window.locateVehicle != null && window.locateVehicle.activeSelf;

        private static bool IsTarget(CameraWindow window, CarAI car) => car != null && _target(window) == car.transform;

        private static Vector3 Centre(Component item)
        {
            var collider = item.GetComponentInChildren<Collider>();
            return collider != null ? collider.bounds.center : item.transform.position;
        }

        private static bool InFrame(Vector3 viewport) =>
            viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;

        // Whether a sighted player could make this out: inside the picture, near enough
        // and not behind a building. Cars and signal poles are too thin to hide anything.
        private static bool InPicture(Camera camera, Component item, out Vector3 viewport, out float distance)
        {
            Vector3 point = Centre(item);
            Vector3 eye = camera.transform.position;
            viewport = camera.WorldToViewportPoint(point);
            distance = Vector3.Distance(eye, point);
            if (!InFrame(viewport) || distance > Range) return false;
            if (!Physics.Linecast(eye, point, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.GetComponentInParent<CarAI>() != null || hit.collider.GetComponentInParent<TrafficLightController>() != null;
        }

        private static List<Sight> Scan(CameraWindow window)
        {
            var sights = new List<Sight>();
            var camera = _camera(window);
            if (camera == null || NoSignal(window)) return sights;
            foreach (var light in UnityEngine.Object.FindObjectsOfType<TrafficLightController>())
                if (InPicture(camera, light, out var view, out float distance))
                    sights.Add(new Sight { Light = light, X = view.x, Distance = distance });
            foreach (var car in UnityEngine.Object.FindObjectsOfType<CarAI>())
            {
                if (IsTarget(window, car))
                {
                    // The game's marker shows the tracked vehicle even behind a building, at any distance.
                    if (!Located(window)) continue;
                    Vector3 view = camera.WorldToViewportPoint(car.transform.position);
                    sights.Add(new Sight { Car = car, X = Mathf.Clamp01(view.x), Distance = Vector3.Distance(camera.transform.position, Centre(car)) });
                }
                else if (InPicture(camera, car, out var view, out float distance))
                    sights.Add(new Sight { Car = car, X = view.x, Distance = distance });
            }
            sights.Sort((a, b) => a.X.CompareTo(b.X));
            return sights;
        }

        private static void MapDirections()
        {
            Directions.Clear();
            var points = UnityEngine.Object.FindObjectsOfType<Waypoint>();
            var previous = new Dictionary<Waypoint, Waypoint>();
            foreach (var point in points)
            {
                if (point.nextWaypoint == null) continue;
                foreach (var next in point.nextWaypoint)
                    if (next != null && !previous.ContainsKey(next)) previous[next] = point;
            }
            foreach (var point in points)
            {
                var light = point.trafficLight;
                if (light == null || Directions.ContainsKey(light)) continue;
                if (previous.TryGetValue(point, out var from))
                    Directions[light] = point.transform.position - from.transform.position;
                else if (point.nextWaypoint != null && point.nextWaypoint.Count > 0 && point.nextWaypoint[0] != null)
                    Directions[light] = point.nextWaypoint[0].transform.position - point.transform.position;
            }
            DebugLogger.Log(LogCategory.Handler, "TrafficCameraHandler", $"{Directions.Count} traffic light directions from {points.Length} waypoints");
        }

        #endregion

        #region Descriptions

        private static string Metres(float distance)
        {
            int metres = Mathf.RoundToInt(distance);
            return metres == 1 ? Loc.Get("traffic_meter") : Loc.Get("traffic_meters", metres);
        }

        private static string Sentence(string text) =>
            string.IsNullOrEmpty(text) || text.EndsWith(".") ? text : text + ".";

        private static string State(TrafficLightController light) => Loc.Get(light.IsGreen() ? "traffic_green" : "traffic_red");

        private static string Place(Sight sight) =>
            Loc.Get(sight.X < 1f / 3f ? "traffic_left" : sight.X > 2f / 3f ? "traffic_right" : "traffic_center");

        // Which way traffic moves in the picture.
        private static string Heading(Camera camera, Vector3 travel)
        {
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            travel = Vector3.ProjectOnPlane(travel, Vector3.up);
            float along = Vector3.Dot(travel, forward), across = Vector3.Dot(travel, right);
            if (Mathf.Abs(along) >= Mathf.Abs(across)) return Loc.Get(along >= 0f ? "traffic_away" : "traffic_toward");
            return Loc.Get(across > 0f ? "traffic_rightward" : "traffic_leftward");
        }

        // The game's label reads "Owner: name" and "License Plate: plate" on two lines.
        private static string Owner(CarAI car) => PanelControls.Clean(car.GetCarName()).Replace("\r", "").Replace("\n", ", ");

        private static string Describe(CameraWindow window, Sight sight)
        {
            var camera = _camera(window);
            string metres = Metres(sight.Distance);
            if (sight.Light != null)
            {
                if (Directions.Count == 0) MapDirections();
                string text = Directions.TryGetValue(sight.Light, out var travel)
                    ? Loc.Get("traffic_light", State(sight.Light), Heading(camera, travel), Place(sight), metres)
                    : Loc.Get("traffic_light_plain", State(sight.Light), Place(sight), metres);
                return _junction != null && _junction.trafficLight == sight.Light ? Loc.Get("traffic_light_tracked", text) : text;
            }
            var car = sight.Car;
            string motion = _speed(car) < StoppedSpeed ? Loc.Get("traffic_stopped") : Heading(camera, car.transform.forward);
            return Loc.Get(IsTarget(window, car) ? "traffic_vehicle_tracked" : "traffic_car", motion, Place(sight), metres, Owner(car));
        }

        private static string CameraLine(CameraWindow window) => Loc.Get("traffic_camera", _index(window) + 1, CameraCount(window));

        private static string Counts(List<Sight> sights)
        {
            int lights = 0;
            foreach (var sight in sights) if (sight.Light != null) lights++;
            return Loc.Get("traffic_counts", lights, sights.Count - lights);
        }

        private static string Status(CameraWindow window, List<Sight> sights)
        {
            var parts = new List<string> { CameraLine(window) };
            // The static covers the whole picture, including the game's status label.
            if (NoSignal(window)) parts.Add(Sentence(NoSignalText(window)));
            else
            {
                string status = StatusText(window);
                if (status.Length > 0) parts.Add(Sentence(status));
                parts.Add(Counts(sights));
            }
            parts.Add(Loc.Get(window.IsTlAllowed() ? "traffic_unlocked" : "traffic_locked"));
            return string.Join(" ", parts);
        }

        #endregion

        #region Tracked vehicle

        // The next waypoint on the vehicle's route that has a traffic light, and the distance along the route to it.
        private static Waypoint NextLight(CarAI car, out float distance)
        {
            distance = 0f;
            var route = car.route;
            if (route == null || route.Count == 0) return null;
            int start = _routeIndex(car);
            Vector3 from = car.transform.position;
            // CarAI moves on to the next waypoint only once it is part of the way to the one after. A vehicle that
            // has just appeared, or has crossed a junction's stop line, has its current waypoint behind it.
            var current = route[start % route.Count];
            if (current != null && Vector3.Dot(car.transform.forward, current.transform.position - from) < 0f) start++;
            for (int i = 0; i < route.Count && distance < 150f; i++)
            {
                var point = route[(start + i) % route.Count];
                if (point == null) return null;
                distance += Vector3.Distance(from, point.transform.position);
                from = point.transform.position;
                if (point.trafficLight != null) return point;
            }
            return null;
        }

        private static IntersectionTrafficLightManager Manager(TrafficLightController light)
        {
            var owner = light.objIntersectionManager;
            if (owner == null) return null;
            return owner.GetComponent<IntersectionTrafficLightManager>() ?? owner.GetComponentInChildren<IntersectionTrafficLightManager>(true);
        }

        // The state of the crossing road's lights at the same junction, if any of them is in the picture.
        private static string Crossing(Camera camera, TrafficLightController light)
        {
            var manager = Manager(light);
            if (manager == null) return null;
            List<TrafficLightController> others = null;
            if (manager.northSouthLights != null && manager.northSouthLights.Contains(light)) others = manager.eastWestLights;
            else if (manager.eastWestLights != null && manager.eastWestLights.Contains(light)) others = manager.northSouthLights;
            if (others == null) return null;
            int green = 0, red = 0;
            foreach (var other in others)
            {
                if (other == null || !InPicture(camera, other, out _, out _)) continue;
                if (other.IsGreen()) green++;
                else red++;
            }
            if (green + red == 0) return null;
            return Loc.Get(red == 0 ? "traffic_green" : green == 0 ? "traffic_red" : "traffic_mixed");
        }

        // Other cars in the picture that are in the junction or waiting at it.
        private static int CarsAt(CameraWindow window, Waypoint junction)
        {
            var camera = _camera(window);
            var manager = Manager(junction.trafficLight);
            Vector3 centre = manager != null ? manager.transform.position : junction.transform.position;
            int count = 0;
            foreach (var car in UnityEngine.Object.FindObjectsOfType<CarAI>())
            {
                if (IsTarget(window, car) || Vector3.Distance(car.transform.position, centre) > JunctionRadius) continue;
                if (InPicture(camera, car, out _, out _)) count++;
            }
            return count;
        }

        private static string Approach(CameraWindow window, Waypoint junction, float distance)
        {
            var camera = _camera(window);
            var light = junction.trafficLight;
            var parts = new List<string> { Loc.Get("traffic_cue", Metres(distance)) };
            parts.Add(InPicture(camera, light, out _, out _) ? Loc.Get("traffic_cue_light", State(light)) : Loc.Get("traffic_cue_light_hidden"));
            string crossing = Crossing(camera, light);
            if (crossing != null) parts.Add(Loc.Get("traffic_cue_crossing", crossing));
            int cars = CarsAt(window, junction);
            if (cars > 0) parts.Add(cars == 1 ? Loc.Get("traffic_cue_car") : Loc.Get("traffic_cue_cars", cars));
            return string.Join(" ", parts);
        }

        private static string TargetReport(CameraWindow window)
        {
            var target = _target(window);
            var car = target != null ? target.GetComponent<CarAI>() : null;
            if (car == null) return Loc.Get("traffic_no_target");
            _sights = Scan(window);
            int index = _sights.FindIndex(sight => sight.Car == car);
            if (index < 0)
            {
                string status = StatusText(window);
                return status.Length > 0 ? Sentence(status) : Loc.Get("traffic_target_hidden");
            }
            _sight = index;
            var parts = new List<string> { Sentence(Describe(window, _sights[index])) };
            var junction = NextLight(car, out float distance);
            if (junction != null)
            {
                parts.Add(Approach(window, junction, distance));
                int light = _sights.FindIndex(sight => sight.Light == junction.trafficLight);
                if (light >= 0)
                {
                    _sight = light;
                    parts.Add(Loc.Get(window.IsTlAllowed() ? "traffic_target_switch" : "traffic_target_selected"));
                }
            }
            return string.Join(" ", parts);
        }

        #endregion

        #region Updates

        private static void Reset(CameraWindow window)
        {
            _window = window;
            _shownCamera = _index(window);
            _status = _pending = "";
            _noise = NoSignal(window);
            _crash = CarAI.anyAccidentHappened;
            _junction = null;
            _mark = 0;
            _green = null;
            _stopped = false;
            _sights.Clear();
            _sight = -1;
        }

        // Postfix on CameraWindow.Update. The status, a lost signal and a crash are spoken in any window,
        // as a sighted player sees them while typing in the terminal. Camera changes and approach cues
        // are spoken only while this window is in front.
        private static void Watch(CameraWindow __instance)
        {
            if (_camera == null) return;
            var window = __instance;
            if (window != _window) Reset(window);
            float now = Time.unscaledTime;
            string raw = RawStatus(window);
            if (raw != _pending)
            {
                _pending = raw;
                _pendingSince = now;
            }
            else if (raw != _status && now - _pendingSince >= Settle)
            {
                _status = raw;
                string status = StatusText(window);
                if (status.Length > 0) ScreenReader.Say(status, false);
            }
            bool noise = NoSignal(window);
            if (noise != _noise)
            {
                _noise = noise;
                if (noise) ScreenReader.Say(NoSignalText(window), true);
            }
            bool crash = CarAI.anyAccidentHappened;
            if (crash != _crash)
            {
                _crash = crash;
                if (crash && Located(window)) ScreenReader.Say(Loc.Get("traffic_crash"), true);
            }
            if (now < _nextCue) return;
            _nextCue = now + CueInterval;
            bool focused = Focused(window);
            int index = _index(window);
            if (index != _shownCamera)
            {
                _shownCamera = index;
                _sight = -1;
                if (focused) ScreenReader.Say(CameraLine(window), false);
            }
            Cue(window, focused);
        }

        // Distance cues for the tracked vehicle's next traffic light, so a light can be switched in time by ear.
        private static void Cue(CameraWindow window, bool focused)
        {
            var target = _target(window);
            var car = target != null && _tracking(window) ? target.GetComponent<CarAI>() : null;
            float distance = 0f;
            var junction = car != null ? NextLight(car, out distance) : null;
            bool speak = focused && Located(window);
            if (junction != _junction)
            {
                if (speak && car != null && _junction != null && _junctionDistance <= JunctionRadius)
                    ScreenReader.Say(Loc.Get("traffic_cue_passed"), false);
                _junction = junction;
                _mark = 0;
                _green = null;
            }
            _junctionDistance = distance;
            if (junction == null)
            {
                _stopped = false;
                return;
            }
            // Marks passed while the vehicle was out of the picture are kept, so the first cue
            // after it comes into view gives the distance at once.
            int mark = -1;
            if (speak) while (_mark < Marks.Length && distance <= Marks[_mark]) mark = Marks[_mark++];
            var light = junction.trafficLight;
            bool green = light.IsGreen();
            bool changed = _green.HasValue && _green.Value != green;
            _green = green;
            float speed = _speed(car);
            bool halted = false;
            if (!_stopped && speed < StoppedSpeed) halted = _stopped = true;
            else if (_stopped && speed > 1f) _stopped = false;
            if (!speak) return;
            if (mark > 0) ScreenReader.Say(Approach(window, junction, distance), true);
            else if (distance > Marks[0]) return;
            else if (halted) ScreenReader.Say(Loc.Get("traffic_cue_stopped"), true);
            else if (changed && InPicture(_camera(window), light, out _, out _))
                ScreenReader.Say(Loc.Get("traffic_cue_changed", State(light)), true);
        }

        private static void SwitchCamera(CameraWindow window, int step)
        {
            var buttons = window.parentButtonsCams != null ? window.parentButtonsCams.transform : null;
            var button = WindowControls.FindButton(buttons, step > 0 ? nameof(CameraWindow.NextCamera) : nameof(CameraWindow.PrevCamera));
            if (!WindowControls.Available(button))
            {
                ScreenReader.Say(Loc.Get(_target(window) != null ? "traffic_follows" : "traffic_no_switch"));
                return;
            }
            button.onClick.Invoke();
            _shownCamera = _index(window);
            _sights = Scan(window);
            _sight = -1;
            ScreenReader.Say(CameraLine(window) + " " + Counts(_sights));
        }

        private static void Step(CameraWindow window)
        {
            var chosen = _sight >= 0 && _sight < _sights.Count ? _sights[_sight] : null;
            _sights = Scan(window);
            if (_sights.Count == 0)
            {
                _sight = -1;
                ScreenReader.Say(NoSignal(window) ? NoSignalText(window) : Loc.Get("traffic_nothing"));
                return;
            }
            int index = chosen == null ? -1 : _sights.FindIndex(sight => chosen.Same(sight));
            _sight = WindowControls.Move(index, _sights.Count);
            ScreenReader.Say(Loc.Get("dialog_control", Describe(window, _sights[_sight]), _sight + 1, _sights.Count));
        }

        // Enter does what a click on the item in the picture does.
        private static void Activate(CameraWindow window)
        {
            var chosen = _sight >= 0 && _sight < _sights.Count ? _sights[_sight] : null;
            if (chosen == null)
            {
                ScreenReader.Say(Loc.Get("traffic_none_selected"));
                return;
            }
            _sights = Scan(window);
            _sight = _sights.FindIndex(sight => chosen.Same(sight));
            if (_sight < 0)
            {
                ScreenReader.Say(Loc.Get("traffic_gone"));
                return;
            }
            var item = _sights[_sight];
            if (item.Car != null)
            {
                ScreenReader.Say(Describe(window, item));
                return;
            }
            // The same check as CursorOverCarCam makes for a click on a light.
            if (!window.IsTlAllowed())
            {
                ScreenReader.Say(Loc.Get("traffic_switch_locked"));
                return;
            }
            item.Light.InvertState();
            _green = _junction != null && _junction.trafficLight == item.Light ? item.Light.IsGreen() : _green;
            ScreenReader.Say(Loc.Get("traffic_switched", State(item.Light)));
        }

        private static string Everything(CameraWindow window)
        {
            _sights = Scan(window);
            _sight = -1;
            if (NoSignal(window)) return Status(window, _sights);
            var parts = new List<string> { CameraLine(window) };
            if (_sights.Count == 0) parts.Add(Loc.Get("traffic_nothing"));
            foreach (var sight in _sights) parts.Add(Sentence(Describe(window, sight)));
            return string.Join(" ", parts);
        }

        /// <summary>Keys for the focused traffic camera window. Opening reads the camera and the picture.</summary>
        internal static void Update(CameraWindow window, bool opening, bool key)
        {
            if (_camera(window) == null || _positions(window) == null)
            {
                DebugLogger.Log(LogCategory.Handler, "TrafficCameraHandler", "The camera window has no traffic camera");
                if (opening || key) ScreenReader.Say(Loc.Get("traffic_unavailable"));
                return;
            }
            if (window != _window) Reset(window);
            if (opening)
            {
                MapDirections();
                _sights = Scan(window);
                _sight = -1;
                // The summary includes the status, so it isn't repeated when it settles.
                _status = _pending = RawStatus(window);
                if (!key) ScreenReader.SayQueued(Status(window, _sights));
            }
            if (!key) return;
            if (Input.GetKeyDown(KeyCode.F2)) ScreenReader.Say(Status(window, Scan(window)));
            else if (Input.GetKeyDown(KeyCode.F5)) ScreenReader.Say(Everything(window));
            else if (ExtraKey) ScreenReader.Say(TargetReport(window));
            else if (WindowControls.Horizontal != 0) SwitchCamera(window, WindowControls.Horizontal);
            else if (WindowControls.Activate) Activate(window);
            else if (WindowControls.Step || Input.GetKeyDown(KeyCode.Tab)) Step(window);
        }

        #endregion
    }
}
