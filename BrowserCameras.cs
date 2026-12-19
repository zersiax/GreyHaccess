using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;

namespace GreyHaccess
{
    /// <summary>
    /// Security cameras on the browser's CCTV page. The game turns the camera with the arrows and WASD.
    /// The mod speaks what a sighted player could see in the picture: notes and signs, people and
    /// appliances, each only while it is in view and not hidden behind something.
    /// </summary>
    public static partial class BrowserHandler
    {
        private const int CameraPanel = 14;
        // Matches GlobalCctv's limits and its widest view.
        private const float PanLimitX = 65f;
        private const float PanLimitY = 35f;
        private const float WideFov = 50.2f;
        private const float NarrowFov = 6f;
        private const float CheckInterval = 0.15f;
        // Items arriving during a long turn are spoken in batches, at most this often.
        private const float BatchInterval = 0.8f;
        private const int BatchDetail = 3;
        // A ray that stops this close to the target has reached the surface the text is printed on.
        private const float SurfaceTolerance = 0.25f;
        // Text whose lines cover fewer pixels than this in the camera image is too small to read.
        // A sticky note line measures about 1.3 pixels without zoom and 12 at full zoom from 7 metres,
        // so notes need zooming, and even the farthest cork boards can be read at full zoom.
        private const float ReadableLinePixels = 6f;
        private const float FallbackImageHeight = 480f;
        // A person this close to an appliance is using it.
        private const float ApplianceReach = 1.3f;
        private const float NearPlane = 0.05f;

        private enum CamKind { StickyNote, Note, Sign, Person, Appliance }

        /// <summary>One thing in the camera picture, as a sighted player would see it at this moment.</summary>
        private sealed class CamItem
        {
            internal Component Source;
            internal CamKind Kind;
            internal string Name;
            internal string Text;
            internal Vector3 Viewport;
            internal bool Readable;
        }

        private static AccessTools.FieldRef<GlobalCctv, List<GameObject>> _cctvNpcs;
        private static AccessTools.FieldRef<GlobalCctv, float> _cctvPanX, _cctvPanY;

        private static bool _camOpen;
        private static Vector3 _camAt;
        private static HelperCamPos _camPosition;
        private static readonly List<SmartApplianceProp> _camAppliances = new List<SmartApplianceProp>();
        // Items in view at the last check, and whether their text could be read.
        private static readonly Dictionary<Component, bool> _camSeen = new Dictionary<Component, bool>();
        private static readonly List<CamItem> _camPending = new List<CamItem>();
        private static readonly RaycastHit[] _camHits = new RaycastHit[32];
        private static float _camNextCheck, _camLastSpoken;
        private static Quaternion _camLastRotation;
        private static float _camLastFov;
        private static Component _camSelected;
        private static string _camSelectedName, _camSelectedPlace;
        private static string _camLimitX, _camLimitY;
        private static bool _camNoise;
        private static int _camZooming;
        private static bool _camZoomLimitSaid;
        private static readonly TextReviewHelper _camReview = new TextReviewHelper();
        private static Component _camReviewSource;

        private static void RegisterCameras(HarmonyLib.Harmony harmony)
        {
            try
            {
                _cctvNpcs = AccessTools.FieldRefAccess<GlobalCctv, List<GameObject>>("instancedNpcs");
                _cctvPanX = AccessTools.FieldRefAccess<GlobalCctv, float>("acumMovLR");
                _cctvPanY = AccessTools.FieldRefAccess<GlobalCctv, float>("acumMovUD");
                harmony.Patch(AccessTools.Method(typeof(BrowserCam), "Update"),
                    prefix: new HarmonyMethod(typeof(BrowserHandler), nameof(AllowCameraTurn)));
            }
            catch (Exception ex) { MelonLogger.Error($"Camera hooks failed: {ex.Message}"); }
        }

        // The game turns on the arrows whatever modifier is held. Control with the arrows reviews a note,
        // so the camera must not turn then. Without Control, the game's own turning and buttons run as usual.
        private static bool AllowCameraTurn(BrowserCam __instance) =>
            !Main.ControlHeld || _browser == null || _browser.browserCam != __instance;

        /// <summary>True while the browser shows a camera picture, not its password panel.</summary>
        internal static bool CameraViewOpen
        {
            get
            {
                if (_browser == null || GetCurrentPanelIndex() != CameraPanel) return false;
                var view = _browser.browserCam;
                var cctv = GlobalCctv.Singleton;
                return view != null && view.browserCamObj != null && view.browserCamObj.activeInHierarchy &&
                    cctv != null && cctv.cctv != null && cctv.IsCameraVisible();
            }
        }

        /// <summary>
        /// Handles the camera page. Returns false on the password panel, which is an ordinary form.
        /// Arrows and WASD stay with the game, which turns the camera itself.
        /// </summary>
        private static bool UpdateCamera()
        {
            if (!CameraViewOpen)
            {
                _camOpen = false;
                _camZooming = 0;
                return false;
            }
            var cctv = GlobalCctv.Singleton;
            if (!_camOpen || (cctv.cctv.transform.position - _camAt).sqrMagnitude > 0.0001f) StartCameraSession(cctv);
            UpdateZoom(cctv);

            if (Input.GetKeyDown(KeyCode.F2))
            {
                DebugLogger.LogInput("F2", "Camera status");
                ScreenReader.Say(CameraStatus(cctv));
            }
            else if (Input.GetKeyDown(KeyCode.F5))
            {
                DebugLogger.LogInput("F5", "Camera list");
                ListCamera(cctv);
            }
            else if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Home) || Input.GetKeyDown(KeyCode.End))
                SelectCameraItem(cctv);
            else if (Main.EnterPressed)
                UseCameraItem(cctv);
            TrackCamera(cctv);
            return true;
        }

        private static void StartCameraSession(GlobalCctv cctv)
        {
            _camOpen = true;
            _camAt = cctv.cctv.transform.position;
            _camPosition = FindCamPosition(cctv);
            _camAppliances.Clear();
            if (cctv.contentOffice != null) _camAppliances.AddRange(cctv.contentOffice.GetComponentsInChildren<SmartApplianceProp>());
            _camSeen.Clear();
            _camPending.Clear();
            _camSelected = null;
            _camSelectedPlace = _camLimitX = _camLimitY = null;
            _camNoise = false;
            _camNextCheck = 0f;
            _camLastSpoken = -BatchInterval;
            _camLastRotation = cctv.cctv.transform.rotation;
            _camLastFov = cctv.cctv.fieldOfView;
            _camReview.Reset();
            _camReviewSource = null;
            ScreenReader.Say(Loc.Get("cam_opened", CameraTitle()), false);
            if (_camPosition == null)
            {
                DebugLogger.Log(LogCategory.Handler, "Browser", "No camera position matches the CCTV camera");
                ScreenReader.Say(Loc.Get("cam_no_position"), false);
            }
        }

        // The game moves its camera to the chosen position, so the position is found by location.
        private static HelperCamPos FindCamPosition(GlobalCctv cctv)
        {
            if (cctv.parentCamPos == null) return null;
            Vector3 at = cctv.cctv.transform.position;
            foreach (var position in cctv.parentCamPos.GetComponentsInChildren<HelperCamPos>(true))
                if ((position.transform.position - at).sqrMagnitude < 0.0001f) return position;
            return null;
        }

        private static string CameraTitle()
        {
            string title = WindowControls.Visible(_browser.browserCam.title);
            return title.Length > 0 ? title : GetPanelName(CameraPanel);
        }

        private static bool NoSignal => _browser.browserCam.noiseStatic != null && _browser.browserCam.noiseStatic.activeInHierarchy;

        private static string NoSignalText()
        {
            var label = _browser.browserCam.noiseStatic.GetComponentInChildren<TMP_Text>();
            string text = WindowControls.Visible(label);
            return text.Length > 0 ? text : Loc.Get("cam_no_signal");
        }

        #region Zoom

        // The game zooms only while its on-screen buttons are held. Page Up and Page Down do the same.
        private static void UpdateZoom(GlobalCctv cctv)
        {
            int direction = Input.GetKey(KeyCode.PageUp) ? 1 : Input.GetKey(KeyCode.PageDown) ? -1 : 0;
            var cam = cctv.cctv;
            if (direction != 0)
            {
                float before = cam.fieldOfView;
                cctv.PressedButton(direction > 0 ? BrowserCam.ButtonCam.ZOOM_IN : BrowserCam.ButtonCam.ZOOM_OUT);
                _camZooming = direction;
                bool atLimit = direction > 0 ? cam.fieldOfView <= NarrowFov + 0.01f : cam.fieldOfView >= WideFov - 0.01f;
                if (atLimit && Mathf.Approximately(before, cam.fieldOfView) && !_camZoomLimitSaid)
                {
                    _camZoomLimitSaid = true;
                    ScreenReader.Say(ZoomText(cam.fieldOfView));
                }
                return;
            }
            if (_camZooming == 0) return;
            _camZooming = 0;
            if (!_camZoomLimitSaid) ScreenReader.Say(ZoomText(cam.fieldOfView));
            _camZoomLimitSaid = false;
        }

        private static float ZoomFactor(float fov) =>
            Mathf.Tan(WideFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(Mathf.Max(fov, 1f) * 0.5f * Mathf.Deg2Rad);

        private static string ZoomText(float fov)
        {
            string factor = ZoomFactor(fov).ToString("0.0", CultureInfo.InvariantCulture);
            if (fov >= WideFov - 0.05f) return Loc.Get("cam_zoom_none");
            return Loc.Get(fov <= NarrowFov + 0.05f ? "cam_zoom_max" : "cam_zoom", factor);
        }

        #endregion

        #region What is in view

        // Everything a sighted player could make out in the picture now, from left to right.
        // Items seen at the last check keep a little margin, so one at the edge isn't announced twice.
        private static List<CamItem> CollectCamera(GlobalCctv cctv)
        {
            var items = new List<CamItem>();
            var cam = cctv.cctv;
            if (NoSignal) return items;
            if (_camPosition != null && _camPosition.helperTexts != null)
            {
                foreach (var helper in _camPosition.helperTexts)
                {
                    var item = TextItem(cam, helper);
                    if (item != null) items.Add(item);
                }
            }
            var people = _cctvNpcs != null ? _cctvNpcs(cctv) : null;
            if (people != null)
            {
                foreach (var body in people)
                {
                    var item = PersonItem(cam, body);
                    if (item != null) items.Add(item);
                }
            }
            foreach (var appliance in _camAppliances)
            {
                var item = ApplianceItem(cam, appliance);
                if (item != null) items.Add(item);
            }
            foreach (var item in items)
                if (item.Kind == CamKind.Person) item.Name = PersonName(item, items);
            items.Sort((a, b) => a.Viewport.x.CompareTo(b.Viewport.x));
            return items;
        }

        private static CamItem TextItem(Camera cam, HelperCamTexts helper)
        {
            var label = helper != null ? helper.wallText : null;
            if (label == null || !label.gameObject.activeInHierarchy) return null;
            string text = NoteText(label);
            if (text.Length == 0) return null;
            var bounds = label.textBounds;
            if (bounds.size.x <= 0f)
            {
                label.ForceMeshUpdate();
                bounds = label.textBounds;
            }
            var center = label.transform.TransformPoint(bounds.center);
            var viewport = cam.WorldToViewportPoint(center);
            if (!InFrame(viewport, helper)) return null;
            // Corners inside the text, so a note half behind a wall still counts as seen.
            var inner = bounds.extents * 0.6f;
            var points = new[] {
                center,
                label.transform.TransformPoint(bounds.center + new Vector3(-inner.x, inner.y, 0f)),
                label.transform.TransformPoint(bounds.center + new Vector3(inner.x, inner.y, 0f)),
                label.transform.TransformPoint(bounds.center + new Vector3(-inner.x, -inner.y, 0f)),
                label.transform.TransformPoint(bounds.center + new Vector3(inner.x, -inner.y, 0f)) };
            int seen = 0;
            foreach (var point in points)
                if (InSight(cam, point, helper.transform)) seen++;
            if (seen < 2) return null;
            int lines = Mathf.Max(1, label.textInfo != null ? label.textInfo.lineCount : 1);
            float lineHeight = bounds.size.y * Mathf.Abs(label.transform.lossyScale.y) / lines;
            return new CamItem
            {
                Source = helper,
                Kind = helper.typeText == HelperCamTexts.TypeText.CompanyName ? CamKind.Sign :
                    helper.TryGetComponent<Collider>(out var trigger) && trigger.isTrigger ? CamKind.StickyNote : CamKind.Note,
                Text = text,
                Viewport = viewport,
                Readable = LinePixels(cam, lineHeight, viewport.z) >= ReadableLinePixels
            };
        }

        private static CamItem PersonItem(Camera cam, GameObject body)
        {
            if (body == null || !body.activeInHierarchy) return null;
            var person = body.GetComponent<NpcAnimWorkDesk>();
            if (person == null || !person.IsVisible()) return null;
            Bounds bounds;
            if (body.TryGetComponent<Collider>(out var collider)) bounds = collider.bounds;
            else
            {
                var mesh = body.GetComponentInChildren<SkinnedMeshRenderer>();
                if (mesh == null) return null;
                bounds = mesh.bounds;
            }
            var viewport = cam.WorldToViewportPoint(bounds.center);
            if (!InFrame(viewport, person)) return null;
            var head = bounds.center + Vector3.up * bounds.extents.y * 0.6f;
            if (!InSight(cam, bounds.center, body.transform) && !InSight(cam, head, body.transform)) return null;
            return new CamItem { Source = person, Kind = CamKind.Person, Viewport = viewport, Readable = true };
        }

        private static CamItem ApplianceItem(Camera cam, SmartApplianceProp appliance)
        {
            if (appliance == null || !appliance.gameObject.activeInHierarchy) return null;
            var mesh = appliance.GetComponentInChildren<Renderer>();
            var center = mesh != null ? mesh.bounds.center : appliance.transform.position;
            var viewport = cam.WorldToViewportPoint(center);
            if (!InFrame(viewport, appliance) || !InSight(cam, center, appliance.transform)) return null;
            return new CamItem
            {
                Source = appliance,
                Kind = CamKind.Appliance,
                Name = Loc.Get(ApplianceKey(appliance)),
                Viewport = viewport,
                Readable = true
            };
        }

        private static string ApplianceKey(SmartApplianceProp appliance) =>
            appliance.typeDevice == NetworkLan.TypeDevice.MICROWAVE ? "cam_microwave" :
            appliance.typeDevice == NetworkLan.TypeDevice.FRIDGE ? "cam_fridge" : "cam_appliance";

        // The name the game shows under the mouse, and the appliance the person stands at.
        private static string PersonName(CamItem item, List<CamItem> items)
        {
            var person = (NpcAnimWorkDesk)item.Source;
            string name = person.GetNpcInfo()?.GetNombreCompleto();
            name = string.IsNullOrEmpty(name) ? Loc.Get("cam_person_unnamed") : Loc.Get("cam_person", name);
            foreach (var other in items)
            {
                if (other.Kind != CamKind.Appliance) continue;
                var offset = other.Source.transform.position - person.transform.position;
                offset.y = 0f;
                if (offset.magnitude <= ApplianceReach)
                    return Loc.Get("cam_person_at", name, Loc.Get(ApplianceKey((SmartApplianceProp)other.Source) + "_at"));
            }
            return name;
        }

        private static string NoteText(TMP_Text label)
        {
            var lines = new List<string>();
            foreach (string line in ScreenReader.PlainText(label.text ?? "").Split('\n'))
                if (line.Trim().Length > 0) lines.Add(line.Trim());
            return string.Join(", ", lines.ToArray());
        }

        private static bool InFrame(Vector3 viewport, Component source)
        {
            if (viewport.z <= NearPlane) return false;
            float margin = _camSeen.ContainsKey(source) ? -0.02f : 0.02f;
            return viewport.x >= margin && viewport.x <= 1f - margin && viewport.y >= margin && viewport.y <= 1f - margin;
        }

        // Nothing solid between the camera and the point. Invisible trigger volumes don't hide anything.
        private static bool InSight(Camera cam, Vector3 point, Transform owner)
        {
            var from = cam.transform.position;
            var ray = point - from;
            float distance = ray.magnitude;
            if (distance < 0.01f) return true;
            int count = Physics.RaycastNonAlloc(from, ray / distance, _camHits, distance + 0.05f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float nearest = float.MaxValue;
            bool own = false;
            for (int i = 0; i < count; i++)
            {
                var hit = _camHits[i];
                bool mine = hit.transform == owner || hit.transform.IsChildOf(owner);
                if (!mine && hit.collider.isTrigger) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    own = mine;
                }
            }
            return own || nearest >= distance - SurfaceTolerance;
        }

        // The height of one line of text in pixels of the camera image.
        private static float LinePixels(Camera cam, float lineHeight, float depth)
        {
            float view = 2f * depth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float image = cam.targetTexture != null ? cam.targetTexture.height : FallbackImageHeight;
            return view <= 0f ? 0f : lineHeight / view * image;
        }

        private static string Direction(Vector3 viewport)
        {
            string column = viewport.x < 1f / 3f ? "left" : viewport.x > 2f / 3f ? "right" : "center";
            string row = viewport.y > 2f / 3f ? "top" : viewport.y < 1f / 3f ? "bottom" : "middle";
            return Loc.Get("cam_dir_" + row + "_" + column);
        }

        private static string KindName(CamItem item)
        {
            switch (item.Kind)
            {
                case CamKind.StickyNote: return Loc.Get("cam_sticky_note");
                case CamKind.Note: return Loc.Get("cam_note");
                case CamKind.Sign: return Loc.Get("cam_sign");
                default: return item.Name;
            }
        }

        private static string Describe(CamItem item)
        {
            string place = Direction(item.Viewport);
            if (item.Text == null) return Loc.Get("cam_item", KindName(item), place);
            return item.Readable ? Loc.Get("cam_item_text", KindName(item), place, item.Text) :
                Loc.Get("cam_item_small", KindName(item), place);
        }

        #endregion

        #region Announcements while turning

        // Speak what comes into view or becomes readable. Items arriving during a long turn are
        // collected and spoken when the camera stops, or in short batches while it keeps moving.
        private static void TrackCamera(GlobalCctv cctv)
        {
            float now = Time.unscaledTime;
            if (now < _camNextCheck) return;
            _camNextCheck = now + CheckInterval;
            var cam = cctv.cctv;
            var parts = new List<string>();
            bool noise = NoSignal;
            if (noise != _camNoise)
            {
                _camNoise = noise;
                if (noise) parts.Add(NoSignalText());
            }

            var items = CollectCamera(cctv);
            var seen = new Dictionary<Component, bool>();
            foreach (var item in items)
            {
                seen[item.Source] = item.Readable;
                bool known = _camSeen.TryGetValue(item.Source, out bool wasReadable);
                if (!known || (item.Readable && !wasReadable))
                {
                    _camPending.RemoveAll(pending => pending.Source == item.Source);
                    _camPending.Add(item);
                }
            }
            _camSeen.Clear();
            foreach (var pair in seen) _camSeen[pair.Key] = pair.Value;
            _camPending.RemoveAll(pending => !_camSeen.ContainsKey(pending.Source));

            if (_camSelected != null)
            {
                var selected = items.Find(item => item.Source == _camSelected);
                string place = selected == null ? null : Direction(selected.Viewport);
                if (place != _camSelectedPlace)
                {
                    bool spokenAnyway = selected != null && _camPending.Exists(pending => pending.Source == _camSelected);
                    if (selected == null) parts.Add(Loc.Get("cam_selected_gone", _camSelectedName));
                    else if (!spokenAnyway) parts.Add(Loc.Get("cam_item", KindName(selected), place));
                    _camSelectedPlace = place;
                }
            }

            AddLimit(parts, ref _camLimitX, PanX(cctv) <= -PanLimitX + 0.5f ? "cam_limit_left" :
                PanX(cctv) >= PanLimitX - 0.5f ? "cam_limit_right" : null);
            AddLimit(parts, ref _camLimitY, PanY(cctv) <= -PanLimitY + 0.5f ? "cam_limit_up" :
                PanY(cctv) >= PanLimitY - 0.5f ? "cam_limit_down" : null);

            bool moving = cam.transform.rotation != _camLastRotation || !Mathf.Approximately(cam.fieldOfView, _camLastFov);
            _camLastRotation = cam.transform.rotation;
            _camLastFov = cam.fieldOfView;
            if (_camPending.Count > 0 && (!moving || now - _camLastSpoken >= BatchInterval))
            {
                parts.Insert(0, Batch(_camPending));
                _camPending.Clear();
            }
            if (parts.Count == 0) return;
            _camLastSpoken = now;
            ScreenReader.Say(string.Join(". ", parts.ToArray()), false);
        }

        private static void AddLimit(List<string> parts, ref string last, string key)
        {
            if (key == last) return;
            last = key;
            if (key != null) parts.Add(Loc.Get(key));
        }

        private static string Batch(List<CamItem> items)
        {
            if (items.Count <= BatchDetail)
            {
                var lines = new List<string>();
                foreach (var item in items) lines.Add(Describe(item));
                return string.Join(". ", lines.ToArray());
            }
            // Group notes and signs by kind, in the order they first appear. People keep their names.
            var shown = new List<CamItem>();
            var counts = new Dictionary<CamKind, int>();
            foreach (var item in items)
            {
                bool grouped = item.Kind != CamKind.Person && item.Kind != CamKind.Appliance;
                if (grouped && counts.ContainsKey(item.Kind))
                {
                    counts[item.Kind]++;
                    continue;
                }
                if (grouped) counts[item.Kind] = 1;
                shown.Add(item);
            }
            var names = new List<string>();
            foreach (var item in shown)
                names.Add(counts.TryGetValue(item.Kind, out int count) && count > 1 ? Loc.Get(PluralKey(item.Kind), count) : KindName(item));
            return Loc.Get("cam_new_items", items.Count, string.Join(", ", names.ToArray()));
        }

        private static string PluralKey(CamKind kind) =>
            kind == CamKind.StickyNote ? "cam_sticky_notes" : kind == CamKind.Note ? "cam_notes" : "cam_signs";

        private static float PanX(GlobalCctv cctv) => _cctvPanX != null ? _cctvPanX(cctv) : 0f;
        private static float PanY(GlobalCctv cctv) => _cctvPanY != null ? _cctvPanY(cctv) : 0f;

        #endregion

        #region Keys

        private static string CameraStatus(GlobalCctv cctv)
        {
            if (NoSignal) return Loc.Get("cam_status_static", CameraTitle(), NoSignalText());
            var turns = new List<string>();
            float x = PanX(cctv), y = PanY(cctv);
            if (Mathf.Abs(x) >= 1f) turns.Add(Loc.Get(x < 0f ? "cam_turn_left" : "cam_turn_right", Mathf.RoundToInt(Mathf.Abs(x))));
            if (Mathf.Abs(y) >= 1f) turns.Add(Loc.Get(y < 0f ? "cam_turn_up" : "cam_turn_down", Mathf.RoundToInt(Mathf.Abs(y))));
            string heading = turns.Count > 0 ? string.Join(", ", turns.ToArray()) : Loc.Get("cam_turn_none");
            int count = CollectCamera(cctv).Count;
            string inView = count == 0 ? Loc.Get("cam_nothing") : Loc.Get("cam_count", count);
            return Loc.Get("cam_status", CameraTitle(), heading, ZoomText(cctv.cctv.fieldOfView), inView);
        }

        private static void ListCamera(GlobalCctv cctv)
        {
            if (NoSignal)
            {
                ScreenReader.Say(NoSignalText());
                return;
            }
            var items = CollectCamera(cctv);
            if (items.Count == 0)
            {
                ScreenReader.Say(Loc.Get("cam_nothing"));
                return;
            }
            var lines = new List<string>();
            foreach (var item in items) lines.Add(Describe(item));
            ScreenReader.Say(Loc.Get("cam_list", Loc.Get("cam_count", items.Count), string.Join(". ", lines.ToArray())));
        }

        // Tab and Shift Tab, Home and End choose an item in view. The mod then follows it while the camera turns.
        private static void SelectCameraItem(GlobalCctv cctv)
        {
            var items = CollectCamera(cctv);
            if (items.Count == 0)
            {
                ScreenReader.Say(NoSignal ? NoSignalText() : Loc.Get("cam_nothing"));
                return;
            }
            int index = items.FindIndex(item => item.Source == _camSelected);
            index = Input.GetKeyDown(KeyCode.Home) ? 0 : Input.GetKeyDown(KeyCode.End) ? items.Count - 1 :
                WindowControls.Next(index, items.Count, Main.ShiftHeld);
            var chosen = items[index];
            _camSelected = chosen.Source;
            _camSelectedName = KindName(chosen);
            _camSelectedPlace = Direction(chosen.Viewport);
            ScreenReader.Say(Loc.Get("cam_position", Describe(chosen), index + 1, items.Count));
        }

        // Enter copies a note. A sticky note with a masked address is copied the way the game's own
        // click does it. Any other readable note is copied as spoken, like text in other reviews.
        private static void UseCameraItem(GlobalCctv cctv)
        {
            var item = ChosenCameraItem(cctv);
            if (item == null) return;
            if (item.Text == null)
            {
                ScreenReader.Say(Describe(item));
                return;
            }
            if (!item.Readable)
            {
                ScreenReader.Say(Loc.Get("cam_copy_small", KindName(item)));
                return;
            }
            var helper = (HelperCamTexts)item.Source;
            if (item.Kind == CamKind.StickyNote && CopyMaskedAddress(helper)) return;
            GUIUtility.systemCopyBuffer = ScreenReader.PlainText(helper.wallText.text ?? "").Trim();
            DebugLogger.Log(LogCategory.Handler, "Browser", $"Camera note copied: {item.Text}");
            ScreenReader.Say(Loc.Get("terminal_copied", item.Text));
        }

        // The chosen item if it is still in view, or null after saying why not.
        private static CamItem ChosenCameraItem(GlobalCctv cctv)
        {
            if (_camSelected == null)
            {
                ScreenReader.Say(Loc.Get("cam_choose_first"));
                return null;
            }
            var item = CollectCamera(cctv).Find(candidate => candidate.Source == _camSelected);
            if (item == null) ScreenReader.Say(Loc.Get("cam_selected_gone", _camSelectedName));
            return item;
        }

        /// <summary>
        /// Control with the arrows reviews the chosen note by line and word, Control Shift with Left and Right
        /// by character, and Control Shift C copies the line or word, as in other reviews. Returns false for
        /// other keys, such as Control L.
        /// </summary>
        private static bool ReviewCameraNote()
        {
            bool up = Input.GetKeyDown(KeyCode.UpArrow), down = Input.GetKeyDown(KeyCode.DownArrow);
            bool left = Input.GetKeyDown(KeyCode.LeftArrow), right = Input.GetKeyDown(KeyCode.RightArrow);
            bool copy = Main.ShiftHeld && Input.GetKeyDown(KeyCode.C);
            if (!(up || down || left || right || copy) || Main.AltHeld || !CameraViewOpen) return false;
            var address = _browser.barAddress;
            if (address != null && address.isFocused) return false;
            var item = ChosenCameraItem(GlobalCctv.Singleton);
            if (item == null) return true;
            if (item.Text == null)
            {
                ScreenReader.Say(Describe(item));
                return true;
            }
            if (!item.Readable)
            {
                ScreenReader.Say(Loc.Get("cam_copy_small", KindName(item)));
                return true;
            }
            bool fresh = _camReviewSource != item.Source;
            if (fresh)
            {
                _camReview.SetContent(((HelperCamTexts)item.Source).wallText.text);
                _camReviewSource = item.Source;
            }
            if (copy)
            {
                string text = _camReview.CopyText();
                if (text == null)
                {
                    ScreenReader.Say(Loc.Get("terminal_nothing_to_copy"));
                    return true;
                }
                GUIUtility.systemCopyBuffer = text;
                DebugLogger.Log(LogCategory.Handler, "Browser", $"Camera review copied: {text}");
                ScreenReader.Say(Loc.Get("terminal_copied", text));
                return true;
            }
            string result;
            if (up || down)
            {
                if (fresh) _camReview.GoToLine(0);
                result = fresh ? _camReview.GetCurrentLineText() : up ? _camReview.LineUp() : _camReview.LineDown();
                if (result == null) result = Loc.Get(up ? "cam_review_top" : "cam_review_bottom");
            }
            else
            {
                // With Shift, move by character.
                result = Main.ShiftHeld ? left ? _camReview.CharacterLeft() : _camReview.CharacterRight() :
                    left ? _camReview.WordLeft() : _camReview.WordRight();
                if (result == null) result = Loc.Get(left ? "cam_review_line_start" : "cam_review_line_end");
            }
            ScreenReader.Say(result.Length == 0 ? Loc.Get("cam_review_blank") : result);
            return true;
        }

        // CursorOverStickyNotesCam copies the first masked line of a clicked note, unmasked, with this notification.
        private static bool CopyMaskedAddress(HelperCamTexts helper)
        {
            foreach (string line in helper.wallText.text.Split('\n'))
            {
                if (!line.Contains("<mark=")) continue;
                if (Clipboard.Singleton == null)
                {
                    DebugLogger.Log(LogCategory.Handler, "Browser", "Clipboard.Singleton is null");
                    ScreenReader.Say(Loc.Get("cam_copy_failed"));
                    return true;
                }
                if (Notifications.Singleton != null)
                    Notifications.Singleton.ShowNotification("Address <b>" + line + "</b> copied to clipboard", Notifications.NotifType.CLIPBOARD);
                Clipboard.Singleton.SetTextCopy(line.UnCensorAddress());
                ScreenReader.Say(Loc.Get("cam_copied_address", ScreenReader.PlainText(line).Trim()));
                return true;
            }
            return false;
        }

        #endregion
    }
}
