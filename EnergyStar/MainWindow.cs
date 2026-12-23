using EnergyStar.Interop;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnergyStar
{
    // The only window. It always exists, to receive messages and own the tray icon, but is usually hidden.
    internal static unsafe class MainWindow
    {
        private const string WindowClass = "EnergyStar.TrayWindow";

        public const nuint HouseKeepingTimer = 1;
        public const nuint BatteryTimer = 2;
        private const nuint RefreshTimer = 3; // Only runs while the window is visible

        // Also the IDs of the controls. 1 and 2 are taken by the Enter and Escape keys.
        public const int CommandShow = 100;
        public const int CommandPause = 101;
        public const int CommandStartup = 102;
        public const int CommandExit = 103;
        private const int CommandOnlyOnBattery = 104;
        private const int CommandTurbo = 105;
        private const int CommandResetAverages = 106;
        private const int CommandAddApp = 107;
        private const int CommandRemoveApp = 108;
        private const int CommandAppList = 109;
        private const int CommandAppPicker = 110;
        private const int CommandCarePlan = 111;
        private const int CommandPlugInAt = 112;
        private const int CommandUnplugAt = 113;
        private const int CommandGuide = 114;
        public const int CommandWake = 115;
        private const int CommandListPicker = 116;
        private const int CommandStopServices = 117;
        private const int CommandStartServices = 118;
        public const int CommandServicesDone = 119;
        private const int CommandSlowServices = 120;
        public const int CommandServicesDeclined = 121;
        public const int CommandServicesSlowed = 122;

        private const int ClientWidth = 380;
        private const int ClientHeight = 636;

        private record Control(IntPtr Handle, int X, int Y, int Width, int Height)
        {
            public string? Text;
        }

        private static readonly List<Control> controls = [];
        private static Control status = null!, drain = null!, averageActive = null!, averagePaused = null!, pause = null!;
        private static Control onlyOnBattery = null!, turbo = null!, slowServices = null!, startup = null!, appList = null!, appPicker = null!;
        private static Control carePlan = null!, careDescription = null!, plugInAt = null!, unplugAt = null!;
        private static Control listPicker = null!, listDescription = null!, services = null!, stopServices = null!, startServices = null!;
        private static bool fillingCareLevels;

        private static readonly (AppList Apps, string Name, string Description)[] lists =
        [
            (Settings.NeverSlowDown, "Never slow down or freeze", "Includes everything these apps start. This list wins over the others."),
            (Settings.AlwaysSlowDown, "Always slow down, even when plugged in", "Except while you are using them."),
            (Settings.FreezeOnBattery, "Freeze on battery", "After 5 to 10 minutes in the background they stop completely: no sync, sound or alerts. Switch to an app to wake it."),
        ];
        private static int currentList;

        // Same order as in the control
        private static string[] listedApps = [];

        private static IntPtr font;
        private static uint taskbarCreatedMessage;

        public static IntPtr Handle { get; private set; }

        public static IntPtr FindRunningInstance() => Shell.FindWindow(WindowClass, null);

        public static void Create()
        {
            var instance = Shell.GetModuleHandle(IntPtr.Zero);
            fixed (char* className = WindowClass)
            {
                var windowClass = new Shell.WNDCLASSEXW
                {
                    cbSize = (uint)sizeof(Shell.WNDCLASSEXW),
                    lpfnWndProc = &WindowProc,
                    hInstance = instance,
                    hIcon = Tray.LoadIcon("active.ico", Shell.GetSystemMetrics(Shell.SM_CXICON)),
                    hIconSm = Tray.LoadIcon("active.ico", Shell.GetSystemMetrics(Shell.SM_CXSMICON)),
                    hCursor = Shell.LoadCursor(0, Shell.IDC_ARROW),
                    hbrBackground = Shell.COLOR_BTNFACE + 1,
                    lpszClassName = className,
                };
                if (Shell.RegisterClassEx(in windowClass) == 0) throw new Win32Exception();
            }

            // Sent to top-level windows when Explorer has (re)started and lost all tray icons
            taskbarCreatedMessage = Shell.RegisterWindowMessage("TaskbarCreated");

            Handle = Shell.CreateWindowEx(0, WindowClass, "EnergyStar", WindowStyle,
                Shell.CW_USEDEFAULT, Shell.CW_USEDEFAULT, 0, 0, 0, 0, instance, 0);
            if (Handle == IntPtr.Zero) throw new Win32Exception();

            // Otherwise blocked when running as administrator, because Explorer does not
            Shell.ChangeWindowMessageFilterEx(Handle, taskbarCreatedMessage, Shell.MSGFLT_ALLOW, 0);
            Power.RegisterPowerSettingNotification(Handle, in Power.PowerSource, 0);
            Power.RegisterPowerSettingNotification(Handle, in Power.BatteryPercent, 0);

            CreateControls();
            Layout(resizeWindow: true);
        }

        private const uint WindowStyle = Shell.WS_CAPTION | Shell.WS_SYSMENU | Shell.WS_CLIPCHILDREN;

        private static void CreateControls()
        {
            status = AddControl("STATIC", "", 0, 0, 16, 14, 348, 20);
            drain = AddControl("STATIC", "", 0, 0, 16, 38, 348, 20);
            averageActive = AddControl("STATIC", "", 0, 0, 16, 62, 348, 20);
            averagePaused = AddControl("STATIC", "", 0, 0, 16, 84, 348, 20);
            pause = AddControl("BUTTON", "&Pause", Shell.WS_TABSTOP, CommandPause, 16, 112, 110, 28);
            AddControl("BUTTON", "Reset a&verages", Shell.WS_TABSTOP, CommandResetAverages, 134, 112, 130, 28);

            const uint checkBox = Shell.WS_TABSTOP | Shell.BS_CHECKBOX;
            onlyOnBattery = AddControl("BUTTON", "Slow down apps only on &battery", checkBox, CommandOnlyOnBattery, 16, 154, 348, 22);
            turbo = AddControl("BUTTON", "Turn off CPU &turbo on battery (heavy work is slower)", checkBox, CommandTurbo, 16, 180, 348, 22);
            slowServices = AddControl("BUTTON", "", checkBox, CommandSlowServices, 16, 206, 348, 22);
            startup = AddControl("BUTTON", "&Start with Windows", checkBox, CommandStartup, 16, 232, 348, 22);

            AddControl("STATIC", "Battery &care plan:", 0, 0, 16, 271, 110, 20);
            carePlan = AddControl("COMBOBOX", "", Shell.WS_TABSTOP | Shell.WS_VSCROLL | Shell.CBS_DROPDOWNLIST, CommandCarePlan, 130, 267, 146, 200);
            foreach (var name in BatteryCare.PlanNames) Shell.SendMessage(carePlan.Handle, Shell.CB_ADDSTRING, 0, name);
            AddControl("BUTTON", "&Guide", Shell.WS_TABSTOP, CommandGuide, 284, 266, 80, 28);
            careDescription = AddControl("STATIC", "", 0, 0, 16, 300, 348, 36);
            const uint levelBox = Shell.WS_TABSTOP | Shell.WS_BORDER | Shell.ES_NUMBER;
            AddControl("STATIC", "Remind me to plug &in at", 0, 0, 16, 343, 140, 20);
            plugInAt = AddControl("EDIT", "", levelBox, CommandPlugInAt, 158, 341, 36, 22);
            AddControl("STATIC", "%, to &unplug at", 0, 0, 200, 343, 92, 20);
            unplugAt = AddControl("EDIT", "", levelBox, CommandUnplugAt, 294, 341, 36, 22);
            AddControl("STATIC", "%", 0, 0, 336, 343, 20, 20);
            foreach (var box in new[] { plugInAt, unplugAt }) Shell.SendMessage(box.Handle, Shell.EM_LIMITTEXT, 3, 0);

            AddControl("STATIC", "App &list:", 0, 0, 16, 384, 60, 20);
            // The height of a combo box includes its open list
            listPicker = AddControl("COMBOBOX", "", Shell.WS_TABSTOP | Shell.WS_VSCROLL | Shell.CBS_DROPDOWNLIST, CommandListPicker, 80, 380, 284, 200);
            foreach (var list in lists) Shell.SendMessage(listPicker.Handle, Shell.CB_ADDSTRING, 0, list.Name);
            Shell.SendMessage(listPicker.Handle, Shell.CB_SETCURSEL, currentList, 0);
            listDescription = AddControl("STATIC", "", 0, 0, 16, 412, 348, 36);
            appList = AddControl("LISTBOX", "", Shell.WS_TABSTOP | Shell.WS_BORDER | Shell.WS_VSCROLL | Shell.LBS_NOINTEGRALHEIGHT, CommandAppList, 16, 452, 260, 92);
            AddControl("BUTTON", "&Remove", Shell.WS_TABSTOP, CommandRemoveApp, 284, 452, 80, 28);
            appPicker = AddControl("COMBOBOX", "", Shell.WS_TABSTOP | Shell.WS_VSCROLL | Shell.CBS_DROPDOWN | Shell.CBS_AUTOHSCROLL, CommandAppPicker, 16, 554, 260, 300);
            AddControl("BUTTON", "&Add", Shell.WS_TABSTOP, CommandAddApp, 284, 553, 80, 28);

            services = AddControl("STATIC", "", 0, 0, 16, 601, 176, 20);
            stopServices = AddControl("BUTTON", "St&op...", Shell.WS_TABSTOP, CommandStopServices, 196, 596, 80, 28);
            startServices = AddControl("BUTTON", "Start", Shell.WS_TABSTOP, CommandStartServices, 284, 596, 80, 28);
        }

        private static Control AddControl(string type, string text, uint style, int id, int x, int y, int width, int height)
        {
            var handle = Shell.CreateWindowEx(0, type, text, Shell.WS_CHILD | Shell.WS_VISIBLE | style, 0, 0, 0, 0, Handle, id, 0, 0);
            if (handle == IntPtr.Zero) throw new Win32Exception();

            var control = new Control(handle, x, y, width, height);
            controls.Add(control);
            return control;
        }

        // Positions are for 96 DPI and get scaled to that of the current display
        private static void Layout(bool resizeWindow)
        {
            var dpi = (int)Shell.GetDpiForWindow(Handle);
            int Scale(int value) => (value * dpi + 48) / 96;

            if (resizeWindow)
            {
                var size = new Shell.RECT { Right = Scale(ClientWidth), Bottom = Scale(ClientHeight) };
                Shell.AdjustWindowRectExForDpi(ref size, WindowStyle, false, 0, (uint)dpi);
                Shell.SetWindowPos(Handle, 0, 0, 0, size.Right - size.Left, size.Bottom - size.Top,
                    Shell.SWP_NOMOVE | Shell.SWP_NOZORDER | Shell.SWP_NOACTIVATE);
            }

            var oldFont = font;
            font = Shell.CreateFont(-Scale(12), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
            foreach (var control in controls)
            {
                Shell.SendMessage(control.Handle, Shell.WM_SETFONT, font, 1);
                Shell.MoveWindow(control.Handle, Scale(control.X), Scale(control.Y), Scale(control.Width), Scale(control.Height), true);
            }
            if (oldFont != IntPtr.Zero) Shell.DeleteObject(oldFont);
        }

        public static void Show()
        {
            RefreshApps();
            RefreshCare();
            Shell.ShowWindow(Handle, Shell.SW_SHOWNORMAL);
            Shell.SetForegroundWindow(Handle);
            Refresh();
            Event.SetCoalescableTimer(Handle, RefreshTimer, 5000, 0, 1000);
        }

        private static void Hide()
        {
            Event.KillTimer(Handle, RefreshTimer);
            Shell.ShowWindow(Handle, Shell.SW_HIDE);
        }

        public static void Refresh()
        {
            if (!Shell.IsWindowVisible(Handle)) return;

            SetText(status, Controller.Status);
            SetText(drain, FormatBattery());
            SetText(averageActive, FormatAverage("Average with EnergyStar", BatteryMeter.WhileActive));
            SetText(averagePaused, FormatAverage("Average while paused", BatteryMeter.WhilePaused));
            SetText(pause, Controller.Paused ? "&Resume" : "&Pause");
            SetChecked(onlyOnBattery, Settings.OnlyOnBattery);
            SetChecked(turbo, Settings.TurboOffOnBattery);
            SetText(slowServices, "Also slow down &Windows services" + (WindowsServices.SlowedCount is var slowed and > 0 ? $": {slowed} slowed down" : " (asks for admin rights)"));
            SetChecked(slowServices, Settings.SlowServices);
            SetChecked(startup, Startup.IsEnabled);
            RefreshServices();
        }

        private static void RefreshServices()
        {
            var running = WorkServices.Running.Length;
            var toStart = WorkServices.ToStart.Length;
            SetText(services, running + toStart == 0 ? "Work services: none" : $"Work services: {running} running" + (toStart > 0 ? $", {toStart} off" : ""));
            Shell.EnableWindow(stopServices.Handle, running > 0);
            Shell.EnableWindow(startServices.Handle, toStart > 0);
        }

        private static void ChangeServices(bool start)
        {
            var names = string.Join("\n", WorkServices.Running.Select(name => "    " + name));
            if (!start && Shell.MessageBox(Handle, $"This stops:\n\n{names}\n\nSave your work and close SOLIDWORKS and its tools first. They may not "
                + "open or find their data until you choose Start here, or restart Windows.\n\nWindows will ask for administrator rights.",
                "Stop work services", Shell.MB_OKCANCEL | Shell.MB_ICONWARNING | Shell.MB_DEFBUTTON2) != Shell.IDOK) return;

            if (WorkServices.Request(start)) SetText(services, start ? "Starting services..." : "Stopping services...");
            else Refresh();
        }

        private static string FormatAverage(string label, BatteryMeter.Average average) =>
            average.Minutes == 0 ? $"{label}: no data yet" : $"{label}: {average.Watts:0.0} W ({average.Minutes} min)";

        private static string FormatBattery()
        {
            if (Controller.Percent is not int percent) return "No battery found";
            if (!Controller.OnBattery) return $"Battery: {percent}%, plugged in";

            var watts = BatteryMeter.GetRecentDrain(Environment.TickCount64, BatteryMeter.ReadEnergy());
            return $"Battery: {percent}%, " + (watts is double value ? $"using about {value:0} W" : "measuring the drain (takes a few minutes)")
                + (Controller.TurboFailed ? " (turbo could not be turned off)" : "");
        }

        private static void RefreshCare()
        {
            Shell.SendMessage(carePlan.Handle, Shell.CB_SETCURSEL, (int)Settings.CarePlan, 0);
            SetText(careDescription, BatteryCare.Description);

            fillingCareLevels = true;
            foreach (var (box, level) in new[] { (plugInAt, BatteryCare.PlugInAt), (unplugAt, BatteryCare.UnplugAt) })
            {
                Shell.SetWindowText(box.Handle, level == 0 ? "" : level.ToString());
                Shell.EnableWindow(box.Handle, Settings.CarePlan == CarePlan.Custom);
            }
            fillingCareLevels = false;
        }

        private static void ChangeCarePlan()
        {
            var selected = (int)Shell.SendMessage(carePlan.Handle, Shell.CB_GETCURSEL, 0, 0);
            if (selected < 0 || selected == (int)Settings.CarePlan) return;

            Settings.SetCarePlan((CarePlan)selected);
            RefreshCare();
            BatteryCare.ResetReminders();
            Controller.CheckReminders();
        }

        // Runs while typing, so a level can be incomplete. Reminders for it wait until the charge level changes.
        private static void ChangeCareLevels()
        {
            if (fillingCareLevels || Settings.CarePlan != CarePlan.Custom) return;

            var plugIn = (int)Shell.GetDlgItemInt(Handle, CommandPlugInAt, 0, false);
            var unplug = (int)Shell.GetDlgItemInt(Handle, CommandUnplugAt, 0, false);
            if (!BatteryCare.IsValid(plugIn, unplug))
            {
                SetText(careDescription, "Not saved: use levels from 5 to 100, with the first lower than the second.");
                return;
            }

            SetText(careDescription, BatteryCare.Description);
            Settings.SetCustomLevels(plugIn, unplug);
            BatteryCare.ResetReminders();
        }

        private static void SetText(Control control, string text)
        {
            if (control.Text == text) return; // Avoids flicker

            control.Text = text;
            Shell.SetWindowText(control.Handle, text);
        }

        private static void SetChecked(Control control, bool value) => Shell.SendMessage(control.Handle, Shell.BM_SETCHECK, value ? 1 : 0, 0);

        private static void RefreshApps()
        {
            var list = lists[currentList];
            SetText(listDescription, list.Description);
            listedApps = list.Apps.Names;
            Shell.SendMessage(appList.Handle, Shell.LB_RESETCONTENT, 0, 0);
            foreach (var name in listedApps) Shell.SendMessage(appList.Handle, Shell.LB_ADDSTRING, 0, name);

            Shell.SendMessage(appPicker.Handle, Shell.CB_RESETCONTENT, 0, 0);
            foreach (var name in EnergyManager.GetRunningApps())
            {
                if (list.Apps.Matches(name) || (list.Apps == Settings.FreezeOnBattery && !EnergyManager.CanFreeze(name))) continue;
                Shell.SendMessage(appPicker.Handle, Shell.CB_ADDSTRING, 0, name);
            }
        }

        private static void AddApp()
        {
            const int maxLength = 260;
            var buffer = stackalloc char[maxLength];
            var length = (int)Shell.SendMessage(appPicker.Handle, Shell.WM_GETTEXT, maxLength, (IntPtr)buffer);
            if (length == 0) return;

            var apps = lists[currentList].Apps;
            var name = AppList.Normalize(new string(buffer, 0, length));
            if (name == null)
            {
                SetText(listDescription, "Not added: use a file name such as app.exe, or a pattern such as adobe*.");
            }
            else if (apps == Settings.FreezeOnBattery && !EnergyManager.CanFreeze(name))
            {
                SetText(listDescription, "Not added: other programs would hang while this one is frozen.");
            }
            else ChangeList(apps, name, true);
        }

        private static void RemoveApp()
        {
            // Nothing selected is -1
            var selected = Shell.SendMessage(appList.Handle, Shell.LB_GETCURSEL, 0, 0);
            if (selected >= 0 && selected < listedApps.Length) ChangeList(lists[currentList].Apps, listedApps[selected], false);
        }

        private static void ChangeList(AppList apps, string name, bool listed)
        {
            if (apps.Set(name, listed)) Controller.ApplyLists();
            RefreshApps();
        }

        private static void HandleCommand(int command, int notification)
        {
            switch (command)
            {
                case CommandShow:
                    Show();
                    break;
                case Shell.IDCANCEL:
                    Hide();
                    break;
                case CommandPause:
                    Controller.SetPaused(!Controller.Paused);
                    break;
                case CommandOnlyOnBattery:
                    Settings.ToggleOnlyOnBattery();
                    Controller.Update();
                    break;
                case CommandTurbo:
                    Settings.ToggleTurboOffOnBattery();
                    Controller.Update();
                    break;
                case CommandSlowServices:
                    Settings.ToggleSlowServices();
                    Controller.Update();
                    break;
                case CommandServicesDeclined:
                    WindowsServices.HelperDeclined();
                    if (Settings.SlowServices) Settings.ToggleSlowServices();
                    Refresh();
                    break;
                case CommandServicesSlowed:
                    WindowsServices.SlowedCount = notification;
                    Refresh();
                    break;
                case CommandStartup:
                    Startup.Toggle();
                    Refresh();
                    break;
                case CommandResetAverages:
                    BatteryMeter.Reset();
                    Refresh();
                    break;
                case CommandAddApp:
                    AddApp();
                    break;
                case CommandRemoveApp:
                    RemoveApp();
                    break;
                case CommandAppPicker when notification == Shell.CBN_DROPDOWN:
                    RefreshApps();
                    break;
                case CommandCarePlan when notification == Shell.CBN_SELCHANGE:
                    ChangeCarePlan();
                    break;
                case CommandPlugInAt or CommandUnplugAt when notification == Shell.EN_CHANGE:
                    ChangeCareLevels();
                    break;
                case CommandGuide:
                    Shell.MessageBox(Handle, BatteryCare.Guide, "Battery care guide", 0);
                    break;
                case CommandListPicker when notification == Shell.CBN_SELCHANGE:
                    currentList = Math.Max(0, (int)Shell.SendMessage(listPicker.Handle, Shell.CB_GETCURSEL, 0, 0));
                    RefreshApps();
                    break;
                case CommandWake:
                    EnergyManager.WakeAll();
                    Refresh();
                    break;
                case CommandStopServices or CommandStartServices:
                    ChangeServices(command == CommandStartServices);
                    break;
                case CommandServicesDone:
                    if (notification > 0) Tray.Notify("Work services", $"{notification} of the services could not be stopped or started.");
                    Refresh();
                    break;
                case CommandExit:
                    Event.PostQuitMessage(0);
                    break;
            }
        }

        private static void HandleTimer(nuint timer)
        {
            switch (timer)
            {
                // One may still be queued after its timer has been stopped
                case HouseKeepingTimer when Controller.Throttling:
                    EnergyManager.ThrottleBackgroundProcesses();
                    break;
                case BatteryTimer when Controller.OnBattery:
                    BatteryMeter.AddSample(Environment.TickCount64, BatteryMeter.ReadEnergy(), Controller.Paused);
                    break;
                case RefreshTimer:
                    Refresh();
                    break;
            }
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case Event.WM_TIMER:
                    HandleTimer((nuint)wParam);
                    return 0;
                case Shell.WM_SYSCOMMAND when (wParam & 0xFFF0) == Shell.SC_CLOSE:
                    // The close button only hides the window. WM_CLOSE by itself comes from --stop and Task Manager.
                    Hide();
                    return 0;
                case Event.WM_CLOSE:
                    Event.PostQuitMessage(0);
                    return 0;
                case Shell.WM_QUERYENDSESSION:
                    // Apps cannot close while they are frozen, and would hold up the shutdown
                    EnergyManager.WakeAll();
                    return 1;
                case Shell.WM_ENDSESSION when wParam != 0:
                    // Windows ends the process after this. The power plan is the only change that would remain.
                    Turbo.Restore();
                    return 0;
                case Shell.WM_COMMAND:
                    HandleCommand((int)wParam & 0xFFFF, ((int)wParam >> 16) & 0xFFFF);
                    return 0;
                case Shell.WM_DPICHANGED:
                    var suggested = (Shell.RECT*)lParam;
                    Shell.SetWindowPos(hwnd, 0, suggested->Left, suggested->Top, suggested->Right - suggested->Left,
                        suggested->Bottom - suggested->Top, Shell.SWP_NOZORDER | Shell.SWP_NOACTIVATE);
                    Layout(resizeWindow: false);
                    return 0;
                case Power.WM_POWERBROADCAST when wParam == Power.PBT_POWERSETTINGCHANGE && lParam != 0:
                    var setting = (Power.POWERBROADCAST_SETTING*)lParam;
                    if (setting->PowerSetting == Power.PowerSource) Controller.SetPowerSource(setting->Data == 1);
                    else if (setting->PowerSetting == Power.BatteryPercent) Controller.SetPercent((int)setting->Data);
                    return 1;
                case Tray.Message:
                    Tray.HandleMessage(wParam, lParam);
                    return 0;
            }

            if (msg == taskbarCreatedMessage && msg != 0) Tray.Add();
            return Shell.DefWindowProc(hwnd, msg, wParam, lParam);
        }
    }
}
