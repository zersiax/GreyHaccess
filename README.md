# GreyHaccess

GreyHaccess is a free screen reader accessibility mod for [Grey Hack](https://store.steampowered.com/app/605230/Grey_Hack/), the hacking simulator by Loading Home. It reads the game's desktop, windows and terminal through your screen reader and braille display, and adds keyboard controls for everything that otherwise needs the mouse. Speech is in English.

Version 1.3.3 is a beta. It was checked against Grey Hack Steam build 27487116 on 64-bit Windows. So far it has been played live through the early tutorial. The rest has passed automated checks inside the game, but not yet live play. Please [report anything that doesn't work](#reporting-problems).

## What it covers

- Startup, game modes, computer setup and the welcome screen
- The desktop, Main Menu, task switching, system tray and notifications
- File Explorer, Open and Save dialogs, Notepad and the code editor
- The terminal, with automatic reading of new output and line, word and character review
- Mail with its templates, the Browser, shops, the bank and router pages
- Security cameras and traffic cameras
- The network map, the LAN map (ScanLan), LAN Configuration and Company Admin
- Student, police and employee records, and trace warnings from Admin Monitor
- The tutorial and the in-game Manual
- Chat, guilds, markets, hardware, logs and the other program windows

## Requirements

- Grey Hack from Steam on 64-bit Windows 10 or 11.
- A screen reader. GreyHaccess reaches it through [Prism 0.17.3](https://github.com/ethindp/prism/releases/tag/v0.17.3), which is included. It was developed and tested with NVDA.
- MelonLoader 0.7.3 or newer. The installer and the Accessibility Mod Manager install it for you.

## Install with the installer

1. Close Grey Hack.
2. Download `GreyHaccess-v1.3.3.zip` from the [latest release](https://github.com/zersiax/GreyHaccess/releases/latest), open it and run `GreyHaccess-Installer.exe`. The same page also has `GreyHaccess-Installer.exe` on its own, which works without the ZIP. The installer isn't signed, so Windows SmartScreen may say it protected your PC. Choose More info, then Run anyway.
3. The installer finds Grey Hack in your Steam libraries and puts the cursor on Install or update. If it doesn't find the game, type the folder that contains `Grey Hack.exe` in the Game folder field, or choose Browse.
4. Press Enter to install. If MelonLoader 0.7.3 or newer is missing, the installer downloads it from its official GitHub release and checks it first. It then installs GreyHaccess and Prism. The status field announces each step and the result, and a message confirms when it's done.
5. Start your screen reader, then start Grey Hack. Listen for “GreyHaccess loaded. F1 for help.” The first start with MelonLoader takes a little longer.

The installer keeps your saves and other mods. It writes only files that are missing or different, and backs up any file it replaces. If something goes wrong, it puts the previous files back. Reinstall all files repairs an installation. Its logs and backups are in `%LOCALAPPDATA%\GreyHaccess\Installer`.

## Install with the Accessibility Mod Manager

The [Accessibility Mod Manager](https://github.com/RealAmethyst/AccessibilityModManager) by Amethyst installs and updates accessibility mods for many games. In the manager, open Sources, choose Zersiax and add it. GreyHaccess then appears under Grey Hack. Install it from there. If the game doesn't have MelonLoader yet, the manager downloads MelonLoader 0.7.3, checks the download and installs it first. Then start your screen reader, start Grey Hack and listen for “GreyHaccess loaded. F1 for help.”

## Install by hand

1. Close Grey Hack and open its folder. In the Steam library, open the context menu on Grey Hack, choose Manage, then Browse local files.
2. If MelonLoader isn't installed yet, download [MelonLoader.x64.zip, version 0.7.3](https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip) and extract it into that folder. `version.dll` and the `MelonLoader` folder then sit next to `Grey Hack.exe`.
3. Extract the whole `GreyHaccess-v1.3.3.zip` into the same folder and allow it to replace older files. You don't need `GreyHaccess-Installer.exe` for this, and you can delete it from the game folder.
4. Check that `prism.dll` is next to `Grey Hack.exe`, that `GreyHaccess.dll` is in `Mods`, and that the `GreyHaccess` folder holds this manual, the licence and Prism's notices.
5. Start your screen reader, then start Grey Hack. Listen for “GreyHaccess loaded. F1 for help.” Ctrl+F11 says which output Prism chose.

## Update or remove

- To update, run the installer of the new version, update in the Accessibility Mod Manager, or extract the new ZIP by hand. Your game and saves aren't changed.
- To remove GreyHaccess, delete `Mods\GreyHaccess.dll`, `prism.dll` and the `GreyHaccess` folder, or uninstall it in the manager. MelonLoader can stay for other mods.
- Earlier test builds put a copy of `prism.dll` in `Mods`. The installer removes it and keeps a backup. If you install by hand, delete `Mods\prism.dll` yourself. Those builds also used `Tolk.dll`, `nvdaControllerClient64.dll` and a `ThirdParty\GreyHaccess` folder, which GreyHaccess no longer needs. Keep the two DLLs if another mod uses them.

## Start playing

- Press F1 for desktop shortcuts. Press Shift+F1 for help with the current app, menu or prompt. Use F11 to stop speech when supported. Ctrl+F11 checks for a reader again and announces the selected device.
- Use Up and Down in the main menu and game mode list. Enter chooses an option, Escape goes back where available and F2 repeats the current state.
- During computer setup, use Tab or Shift+Tab between fields. Enter on Next submits the form. Passwords are kept out of field announcements.
- On the welcome screen, Tab or Shift+Tab chooses a button. Press Enter to activate it. F2 repeats the panel.
- Once the desktop opens, try Ctrl+D, then Home. Page Down steps through each icon. Enter opens the selected icon. F7 opens the Main Menu if you want to start another program.
- The tutorial reads each step as it appears, even while a menu or another window is open. Ctrl+F1 repeats the current step from anywhere.
- F2 usually repeats the current item, window or text. F5 reads a longer list or passage where available.

## Desktop and windows

- Ctrl+D shows the desktop and puts keyboard focus on an available icon. Press it again to restore the windows the game minimized.
- F3 goes to the next task and F4 to the previous one. They wrap and can restore minimized windows. The announcement includes the task's position.
- A program started from a terminal that is connected to another computer works on that computer. Its title includes the address and computer name. While such a window is open, the mod says “this computer” for your own File Explorer and Terminal windows. File Explorer also gives its folder.
- Hold Left Ctrl and press Tab to use the game's task switcher. Release Ctrl to switch or press Escape to cancel.
- When a text field gets focus, its label, “edit” and its contents are read, or “Blank” if it is empty. Passwords are read as “Hidden”. So are addresses and accounts while the game's streaming mode hides them. This also applies when the game's own Tab moves to a field.
- Ctrl+W requests that the focused window close. If the app asks about unsaved changes, choose a response in the prompt.
- F7 opens the Main Menu with Programs first. This is the menu the tutorial asks you to open. Use Up, Down, Home or End. Enter or Right on Programs opens its submenu. Enter chooses an item. Left or Escape leaves Programs. Escape at the top level closes the menu.
- Ctrl+F8 reads past notifications, newest first. Ctrl+Shift+F8 moves forward again.
- F8 enters the system tray. Left and Right move between available items, including the menu, network, resource indicators, clipboard and clock. Enter activates an item. Use Up and Down in the Wi-Fi list. Escape leaves a panel. F8 or Escape leaves the tray.

## Capitals and spelling

Passwords, file names and commands in Grey Hack are case-sensitive.

- Wherever the mod reads a single character, a capital letter is read with “cap” before it. This covers Left and Right in the terminal, text fields and editors, character review, and a single deleted or selected character. Characters you type are echoed by your screen reader, with its own settings for capitals.
- Every review mode moves by character with Ctrl+Shift+Left and Ctrl+Shift+Right: the terminal, Mail and its templates, the PDF reader, the Manual and camera notes. Ctrl+Shift+Right starts at the first character of the current word and Ctrl+Shift+Left at its last. After a line move they start at the ends of the line. Ctrl+Left and Ctrl+Right then continue from that character's word.
- Press F2 twice quickly to spell. In review it spells the current word, or the line after a line move. Outside review it spells what you typed after the terminal prompt, the line or selection in a text field, or the line in Notepad and the code editor. In a text field Shift+F2 twice spells too. A third press reads normally again.
- Each spelled character is spoken on its own. Braille shows the whole text. Your screen reader names the symbols, so set its punctuation level high enough for the ones you need.

## Files and folders

The same icon controls work on the desktop, in File Explorer and in the file list of an Open or Save dialog.

- Page Down and Page Up step forward and back in file order. Home and End go to the ends. The desktop includes Trash after the other icons.
- The arrows move through the game's grid. Enter opens the selected item. F2 reports the location, item count and selection. F5 lists the selectable items.
- In File Explorer, Alt+Up goes to the parent folder. Alt+Left and Alt+Right follow folder history.
- On the desktop and in File Explorer, F9 opens the selected item's menu. Shift+F9 opens the folder menu, which can include New File, New Folder, Paste and Properties. F9 with no selection also opens the folder menu.
- Use Up, Down, Home or End in a context menu. F2 repeats the option. Enter activates it and Escape cancels.
- Each computer has its own File Explorer window. To work on both, open your own from the desktop or F7, and run `FileExplorer.exe` in the connected terminal. F3 and F4 switch between them, and F2 says which computer you are on.
- To copy a file to the other computer, press F9 on it and choose Copy. Switch windows, go to the destination folder, press Shift+F9 and choose Paste.
- In Properties, F2 or F5 reads the available file details. Ctrl+W closes the window.

### Open and Save dialogs

- Choose a file or destination with the icon keys. Ctrl+Enter confirms and Escape cancels.
- In a Save dialog, F10 moves between the file list and the name field. When Allow Import is available, Shift+F10 toggles it.
- From the file list, Ctrl+Shift+N requests a new folder when the dialog allows it.
- In a confirmation prompt, Tab and Shift+Tab move between controls. Left and Right work outside text fields. Enter activates the selected button. Escape prefers Cancel, then No. A message with only OK can be dismissed with Enter or Escape.

## Terminal

- New output is spoken automatically, in order, followed by the prompt. Pressing Enter on a new command, Ctrl+C or F11 silences output that is still being read.
- Up and Down recall command history, Tab requests completion and Left and Right give caret feedback.
- F2 reads the current line and its position. F5 reads up to ten recent lines.
- Ctrl+Up starts line review. Ctrl+Up and Ctrl+Down move through the output. Ctrl+Home and Ctrl+End jump to the beginning and end during review. F5 reads up to ten lines starting at the review position.
- Ctrl+Right starts at the first word and moves forward. Ctrl+Left starts at the last word and moves backward. Add Shift to move by character. Ctrl+Shift+C copies the current word or line.
- Ctrl+Shift+V pastes in the terminal. In the game's other text fields, such as those in Mail and the Browser, both Ctrl+V and Ctrl+Shift+V paste. The mod then says what was pasted, or why nothing was.
- Move down past the last line or type to return to live input. Hidden input is announced without its contents.

## Notepad and code editor

- Use the game's editing keys. Left and Right report characters. Up, Down, Home and End give line or caret feedback.
- F2 reads the line, line number and column. F5 reads selected text or the rest of the document from the caret.
- In the code editor, Ctrl+B compiles. Shift+F5 reads all compiler output. Ctrl+F5 and Ctrl+Shift+F5 read the next and previous output lines.
- Ctrl+O opens a file and Ctrl+S saves. Use the file dialog keys above when prompted.

## In-game PDF reader and News

- In the PDF reader, Ctrl+O opens a document. Up and Down read by line. Home and End go to the first and last lines. F2 repeats the current line and F5 reads the document.
- Ctrl+Left and Ctrl+Right move by word, and with Shift by character. Ctrl+Shift+C copies the current word or line. Each open document keeps its own reading position. Only displayed text is available. Images have no description.
- In News, Up and Down browse headlines. Home and End go to the first and last. F2 repeats a headline. Enter or F5 reads its category, date, summary and any highlight.
- Left and Right change the News category. Ctrl+R refreshes the feed.

## Mail

- On the sign-in panel, Tab and Shift+Tab move between Account, Password and Sign in. Ctrl+Enter submits. F2 reads the field. Filled passwords read as “Hidden”.
- When the game masks addresses, Mail applies that masking to speech, braille and message review. Changing a streaming option clears the current review text.
- Up and Down select messages. I and O choose Inbox and Outbox. Alt+Up and Alt+Down move within a thread. F2 repeats the selected message, including its text.
- Ctrl+Up and Ctrl+Down review lines. Ctrl+Left and Ctrl+Right review words, and with Shift characters. Ctrl+Shift+C copies the current word or line.
- A reads the attachment name. Shift+A opens the download dialog. Delete requests deletion of the selected message.
- W starts a draft. R replies to the selected message. Tab and Shift+Tab move through draft fields. F2 reads the field and F10 opens the attachment picker.
- In a draft, Escape leaves a text field for the templates. Up and Down browse templates and Enter selects one. Backspace outside a field returns to the inbox.
- A template replaces the body field with text and can leave blanks, such as the name of the person you pretend to be. Tab goes from the recipient to the text and then to each blank. Enter on a blank opens a small window where you type or paste the value. Enter accepts it and Escape cancels. F2 repeats where you are.
- Outside a text field, Ctrl+Up, Ctrl+Down, Ctrl+Left and Ctrl+Right review the template's text, and Ctrl+Shift+Left and Ctrl+Shift+Right move by character.
- “Remove template”, the last Tab stop, brings back the empty body field. The reverse shell template also has its settings here. The game requires a public IP address and port before it sends that email.
- If blanks are still empty, the first Ctrl+Enter names them. Press it again to send anyway.
- Ctrl+Enter sends the draft or an open reply. Use it only when ready to send.

## Browser

- Ctrl+L selects the address for editing. Enter submits through the game's address field. F2 repeats the address, selected field or current page.
- Alt+Left and Alt+Right move through history. Alt+H goes home and Alt+R reloads.
- On the search page, Tab or Escape returns to search. Enter submits a query. Up and Down move through results and Enter opens a result. Alt+N, Alt+P and Alt+L request new, popular and lucky results.
- On a web page, Up and Down read items in order. Tab and Shift+Tab jump between interactive elements. Enter activates a link, button or field.
- In forms, Tab and Shift+Tab focus fields, choices and buttons. Left and Right preview a dropdown choice or move a slider. Enter applies a choice and Space changes a checkbox. Shift+F5 lists the controls. Filled passwords read as “Hidden”.
- Up and Down review a form without changing it. Enter activates the reviewed control. In a field with several lines, Up and Down move the cursor instead.
- When the site shows a message, F2 repeats it and Enter or Escape closes it. Keys don't reach the form behind it.
- In shops and job lists, Up, Down, Home and End read the entries and Enter opens one. Tab reaches the filters, the account to pay from and the other sections. Enter only opens an item's purchase window. Buying is a separate step there.
- In the bank, Up and Down read transactions and Tab reaches the actions. Check the destination, amount and fee, then press Enter twice to send money.
- Alt+B opens the bookmarks, even from the address field. Up, Down, Home and End move through the list. Enter opens a bookmark and Delete removes it at once. The last item adds the current page. Escape or Alt+B closes the list.

### Router pages

Port forwarding and firewall rules are on the router's page, usually at the router's address with port 8080.

- Up, Down, Home and End read the rules. Each one is a single line, and says when it is protected, selected for removal or not saved yet. F5 reads all rules and F2 repeats the current one.
- Enter edits the rule you hear. Tab and Shift+Tab move through its fields, and every field says its rule number. Each rule has its own Save button.
- Space selects the rule for removal. “Remove selected” is on the Tab path after the rules.
- “Add Entry” adds a rule and puts you in its first field. The Port Forwarding, Firewall and Help buttons are at the start of the Tab path.
- Protected rules can't be changed.

### Security cameras

A camera page asks for its password first. That panel works like any other form. Once the picture shows, the mod reads what a sighted player could see in it.

- The arrow keys or W, A, S and D turn the camera, as in the game. Notes, signs, people and break room appliances are spoken as they come into view, with their place in the picture, such as “top left”. While you keep turning, they are spoken in short batches. The mod also says when the camera reaches its left, right, top or bottom limit.
- Page Up and Page Down zoom in and out while you hold them. The zoom is spoken when you let go.
- Text is only read when it is large enough in the picture. Without zoom, most notes are “too small to read”. Turn until the note is in the center, then zoom in. The mod reads the note as soon as it can be read.
- F5 lists what is in view, from left to right. F2 reads the camera, its direction and zoom.
- Tab and Shift+Tab, Home and End choose an item in view. While you turn, the mod says where the chosen item moves and when it leaves the picture. This helps to center a note before you zoom.
- Enter copies the chosen note. Ctrl+Up and Ctrl+Down read it by line, Ctrl+Left and Ctrl+Right by word and Ctrl+Shift+Left and Ctrl+Shift+Right by character. Ctrl+Shift+C copies the line or word. The camera doesn't turn while Ctrl is held.
- A person's name is the one the game shows under the mouse. Notes hidden behind a wall or a cubicle aren't read.
- When the game masks addresses for streaming, Enter on a sticky note copies the masked address, as a click does in the game.

## Student, police and employee records

- Page Down and Page Up go to the next and previous person. The mod says the name and the record's position.
- Up and Down read the details. F5 reads the whole record and F2 repeats a line.
- Enter on a grade or a year edits it. Enter on another detail copies it.
- In police records, Enter on “Criminal charges” adds a charge. Type the year, then press Tab for the crime. Delete removes the charge you hear.
- Ctrl+S saves the record. Changes are lost if you go to another person first.
- Tab also reaches “Delete the whole record” and the database connection. “Fire worker” appears in the records of a company you own, and the game doesn't ask for confirmation.
- The hiring window works the same way. Tab to the company and job first, then browse the candidates.

## Admin Monitor

AdminMonitor.exe is the only program that warns you about an active trace. Open it before you start on a target and leave it open. You don't have to keep it in front.

- The mod says when an administrator starts a trace, from which address, and how much time is left. It speaks in any window.
- The time left is spoken again at 10, 5, 3, 2 and 1 minutes, then at 30 and 10 seconds.
- Ctrl+F2 reads the time left from any window. With several traces it names each address.
- A cancelled or completed trace is announced too. Ctrl+F8 shows these messages again.
- In the window itself, F2 reads the administrator's status, Up and Down read the log and F5 reads all of it.

## Traffic cameras

`camera_link_system` and `locate_vehicle` open the Traffic Camera window. The mod reads only what the camera picture shows.

- When the window opens, and with F2, the mod says which camera is in use, the status, how many traffic lights and cars are in view and whether the lights are locked.
- Left and Right switch cameras, like the window's arrow buttons. While a vehicle is tracked, the camera follows it and can't be switched.
- Up, Down, Home and End go through the traffic lights and cars in the picture, from left to right. You hear a light's color or a car's owner and license plate, which way the traffic moves, where it is in the picture and how far it is from the camera. F5 reads them all.
- Enter switches the traffic light you hear, as a click on it does. This works only when the lights are unlocked. A junction changes all its lights every 5 seconds, so a light you switch keeps its color only until the next change.
- T reads the tracked vehicle and selects its next traffic light, so Enter switches that light.
- “Locating vehicle...”, “Vehicle located”, “The vehicle is missing”, “No Signal” and a crash are spoken in any window.
- While the window is in front and the vehicle is in the picture, its distance to its next traffic light is spoken at 45, 30 and 15 meters. You also hear the light's color, the crossing road's color and other cars at the junction. A change of its light, a stop at the light and passing the junction are spoken too.

## Preferences, tutorial and other windows

- In Preferences use Tab, Shift+Tab, Up, Down, Home and End. F2 repeats the selection and F5 lists controls. Enter or Space chooses. Left and Right adjust audio or preview a tutorial choice. Enter applies the preview and Escape cancels it.
- In Appearance, F6 and Shift+F6 switch sections and Tab moves between controls.
- On the network map, F2 reports the state. Up and Down browse history. S toggles saved computers, N opens the add dialog and C centers the map. In the saved list use Up and Down to move, Enter to choose, E to edit, Delete to remove and Escape to leave.
- In a mission prompt F2 repeats the details, Enter accepts and Escape cancels. In server rules F2 reads the rules, Enter agrees and Escape cancels.

- Chat, guilds, markets, the log viewer, hardware installation, purchases, file transfers, accounts, users, hardware details, desktop zones and windows made by scripts each have their own keys. Press Shift+F1 in the window to hear them.

## Manual

- Up, Down, Home and End move through sections and entries. Enter opens one. Backspace returns from a page to its list, then goes up a level.
- An entry is read when it opens. Up and Down then read its lines. Ctrl+Left and Ctrl+Right move by word, and with Shift by character. Ctrl+Shift+C copies the current word or line. C reads the whole page and R repeats your position.
- Tab and Shift+Tab move between links, headings and the Source Code button. Enter opens a link or button, and expands or collapses a heading.
- Ctrl+F searches all entries. The number of matches is spoken when you pause typing. Enter or Down goes to the results.
- Alt+Left and Alt+Right follow the page history, for example back from a link. Alt+H goes to the main sections.
- Basics, under Scripting, opens the GreyScript guide. Page Up and Page Down change pages, and Enter on a line of the contents goes to that chapter.

## Tutorial

- Some steps have a Next button. Press N or Enter to go on. Backspace goes back when a Back button is available, and R repeats the step.
- Other steps wait until you do something, such as opening the Main Menu. They have no Next button, and the mod says so. Enter takes you to the window, menu or desktop where the action happens. The next step is read when the game accepts the action.
- Ctrl+F1 repeats the current step from any window. Ctrl+Shift+F1 returns to the tutorial window. M opens the Manual page a step links to.
- S or Escape asks whether to turn the whole tutorial off. The game asks you to confirm.
- If the tutorial stopped early in an older version, start the game and listen for the pending step. It tells you where to continue, usually Settings in the Main Menu.

## LAN map (ScanLan)

- Up, Down, Home and End read the devices. Left goes to the device this one is connected to. Right goes to the first device connected to it. F5 reads the whole map.
- Enter or F9 opens a device's menu, with its details, gateway, subnet and a ping simulation. For a ping, choose the destination and press Enter. Hubs can't be chosen.
- Tab and Shift+Tab reach the buttons that show IP addresses and subnets, and the one that scans again. The mod reads addresses and subnets while they are shown on the map. After you open a device's details, Tab also reaches its values and Enter copies one.

## LAN Configuration

- When the window opens, the list of your rented networks has the cursor. Left and Right preview a network, Enter chooses it. Tab reaches Connect.
- After you connect, Up and Down read the devices, as on the LAN map. New devices, devices marked for removal and addresses still to set are read with each device. F5 reads the network, root password, speed, administrator and the panel below the map, then the whole map.
- While configuration mode is on, Enter or F9 on a device lists the changes you can make: add a device (opens the game's menu of device types), set its address, remove it, or undo a removal. Up and Down choose, Enter runs, Escape closes. Each change reads the shopping cart.
- Tab reaches the other buttons. They are named as their tooltips: configuration mode, Apply changes, Restore changes, Bank Balance, Monthly Invoice, Shopping Cart, the network actions and the network speed.
- Apply changes and Restore Payment take money without a question from the game. The first Enter says the price; press Enter again to go ahead, or Escape to cancel. Backup, reset, delete, hiring and firing the administrator and a speed upgrade use the game's own question.
- The address window starts in the local address. Tab reaches the gateway for computers, then Apply and Cancel.

## Company Admin

- Tab and Shift+Tab reach the map buttons, admin restore, the internet speed, the company list and the rshell settings. Up and Down read the company's devices.
- Admin restore is read as a switch. Enter, Space, Left or Right turns it on or off.
- Choosing another company or a faster internet speed works like other lists: Left and Right preview, Enter chooses. The game asks before it charges for a speed upgrade.
- Enter or F9 on a device opens its menu, which also offers Open rshell.

## Troubleshooting

If startup is silent, make sure your reader and the game are on the same Windows desktop. Press Ctrl+F11, then F1. You can also use Ctrl+F11 after restarting the reader. A reader change normally takes effect on the next announcement after Prism detects it.

If this still gives no feedback, check `MelonLoader\Latest.log` in the game folder for `GreyHaccess`. A `Prism output device` line names the selected device. If Prism reports no available device, check that the reader or Windows audio output is available. If Prism fails to load, check that the supplied 64-bit `prism.dll` is next to `Grey Hack.exe`. If the log has no `GreyHaccess` line at all, MelonLoader isn't loading the mod. Check that `GreyHaccess.dll` is in `Mods` and that `version.dll` is next to `Grey Hack.exe`.

If a key appears to do nothing, press F2 to identify the focused window or prompt. A menu or prompt can take priority over an application underneath it.

## Reporting problems

Open an issue on [GitHub](https://github.com/zersiax/GreyHaccess/issues). Mention the GreyHaccess version, your screen reader and its version, the window you were in, the keys you pressed, what you expected and what you heard.

F12 turns detailed logging on and off. The log is `MelonLoader\Latest.log` in the game folder. Debug logs can contain game text, addresses and message content, so review and redact a log before sharing it.

## Building from source

The repository holds only the mod's own code. Building it needs:

- the .NET SDK and the .NET Framework 4.7.2 targeting pack,
- Grey Hack with MelonLoader 0.7.3, whose assemblies the build references,
- the Prism 0.17.3 Windows x64 release, as described in [docs/Prism.md](https://github.com/zersiax/GreyHaccess/blob/main/docs/Prism.md).

```powershell
dotnet build .\GreyHaccess.csproj -c Release -p:DeployMod=false
```

Without `-p:DeployMod=false`, the build also copies the mod and Prism into the game folder. The default game folder is the usual Steam location. Pass `"-p:GameDir=D:\SteamLibrary\steamapps\common\Grey Hack"` for another one. `scripts\Package-Release.ps1 -Version 1.3.3` builds the installer and the two release archives in `dist`. The installer also needs the .NET Framework 4.8 targeting pack.

## Licence and credits

- GreyHaccess is free software under the [MIT License](https://github.com/zersiax/GreyHaccess/blob/main/LICENSE). It contains no code from Grey Hack.
- [Prism](https://github.com/ethindp/prism) is included unmodified under the Mozilla Public License 2.0. Its notice and licences are in the `GreyHaccess\Prism` folder.
- [MelonLoader](https://github.com/LavaGang/MelonLoader) is not included. It is installed from its official release.
- Grey Hack is made by Loading Home. GreyHaccess is a fan-made mod and is not affiliated with or endorsed by Loading Home.
