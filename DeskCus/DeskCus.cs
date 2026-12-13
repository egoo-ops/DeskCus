using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;
using System.Globalization;

namespace DeskCus
{
    public sealed class CustomizationProfile
    {
        public string Name { get; set; }
        public string Theme { get; set; }
        public string WallpaperPath { get; set; }
        public bool DesktopIconsVisible { get; set; }
        public int TaskbarAlignment { get; set; }
        public bool SoundsEnabled { get; set; }
        public bool? TaskbarAccentEnabled { get; set; }
        public string TaskbarAccentColor { get; set; }
        public bool? CatEnabled { get; set; }
        public string CatFurColor { get; set; }
        public string CatCollarColor { get; set; }
        public int? CatSize { get; set; }
        public int? CatFollowSpeed { get; set; }
        public string CatAccessory { get; set; }
        public bool? CatMeowEnabled { get; set; }
        public int? CatMeowVolume { get; set; }
        public bool? CharacterBuddyEnabled { get; set; }
        public bool? CatRiderEnabled { get; set; }
        public string ShotgunMode { get; set; }
        public bool? ShotgunSoundEnabled { get; set; }
        public int? ShotgunSoundVolume { get; set; }
    }

    public sealed class CatSettings
    {
        public bool Enabled { get; set; }
        public string FurColor { get; set; }
        public string CollarColor { get; set; }
        public int Size { get; set; }
        public int FollowSpeed { get; set; }
        public string Accessory { get; set; }
        public bool MeowEnabled { get; set; }
        public int MeowVolume { get; set; }
        public bool CharacterBuddyEnabled { get; set; }
        public bool CatRiderEnabled { get; set; }
        public string ShotgunMode { get; set; }
        public bool ShotgunSoundEnabled { get; set; }
        public int ShotgunSoundVolume { get; set; }

        public CatSettings()
        {
            Enabled = false;
            FurColor = "#000000";
            CollarColor = "#39AAA3";
            Size = 72;
            FollowSpeed = 5;
            Accessory = "None";
            MeowEnabled = true;
            MeowVolume = 30;
            ShotgunMode = "Off";
            ShotgunSoundEnabled = true;
            ShotgunSoundVolume = 50;
        }

        internal static string GetDefaultShotgunSoundPath()
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads", "1213.mp3");
            return path;
        }
    }

    internal static class CharacterSprites
    {
        internal const int FrameSize = 300;
        internal static readonly Bitmap Atlas = LoadBitmap("DeskCus.CharacterAtlas.png");
        internal static readonly Bitmap ArmedAtlas = LoadBitmap("DeskCus.ArmedCharacterAtlas.png");
        internal static readonly Bitmap Shotgun = LoadBitmap("DeskCus.Shotgun.png");
        internal static readonly Bitmap MuzzleFlash = LoadBitmap("DeskCus.MuzzleFlash.png");

        private static Bitmap LoadBitmap(string resourceName)
        {
            using (Stream stream = typeof(CharacterSprites).Assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("An embedded character or shotgun sprite is missing: " + resourceName);
                using (Bitmap image = new Bitmap(stream))
                    return new Bitmap(image);
            }
        }

        internal static void DrawFrame(Graphics graphics, int frame, Rectangle destination)
        {
            graphics.DrawImage(Atlas, destination,
                frame % 4 * FrameSize, frame / 4 * FrameSize,
                FrameSize, FrameSize, GraphicsUnit.Pixel);
        }

        internal static void DrawArmedFrame(Graphics graphics, int frame, Rectangle destination)
        {
            graphics.DrawImage(ArmedAtlas, destination,
                frame % 2 * FrameSize, 0,
                FrameSize, FrameSize, GraphicsUnit.Pixel);
        }

        internal static void DrawShotgun(Graphics graphics, Rectangle destination)
        {
            graphics.DrawImage(Shotgun, destination,
                0, 0, FrameSize, FrameSize, GraphicsUnit.Pixel);
        }

        internal static void DrawMuzzleFlash(Graphics graphics, Rectangle destination)
        {
            graphics.DrawImage(MuzzleFlash, destination,
                0, 0, MuzzleFlash.Width, MuzzleFlash.Height, GraphicsUnit.Pixel);
        }
    }

    internal sealed class ShotgunSoundPlayer : IDisposable
    {
        private const string DeviceAliasPrefix = "DeskCusShotgun";
        private string currentPath;
        private string deviceAlias;
        private int nextAliasNumber;
        private int volume = 50;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
        private static extern int MciSendString(string command, StringBuilder returnValue,
            int returnLength, IntPtr callback);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciGetErrorStringW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MciGetErrorString(int errorCode, StringBuilder errorText, int textLength);

        public bool IsConfigured
        {
            get { return deviceAlias != null; }
        }

        public void Configure(bool enabled, int requestedVolume)
        {
            if (requestedVolume < 0 || requestedVolume > 100)
                throw new ArgumentOutOfRangeException("requestedVolume");
            volume = requestedVolume;
            if (!enabled)
            {
                Close();
                return;
            }

            string path = CatSettings.GetDefaultShotgunSoundPath();
            try
            {
                path = Path.GetFullPath(path);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidOperationException("The selected shotgun sound path is invalid.", ex);
            }
            catch (NotSupportedException ex)
            {
                throw new InvalidOperationException("The selected shotgun sound path is invalid.", ex);
            }
            if (String.Equals(path, currentPath, StringComparison.OrdinalIgnoreCase))
            {
                SetDeviceVolume(deviceAlias, volume);
                return;
            }
            if (!File.Exists(path))
                throw new FileNotFoundException("The shotgun sound MP3 is missing from your Downloads folder.", path);

            string newAlias = DeviceAliasPrefix + nextAliasNumber.ToString(CultureInfo.InvariantCulture);
            nextAliasNumber++;
            EnsureSuccess(MciSendString(
                "open \"" + path + "\" type mpegvideo alias " + newAlias,
                null, 0, IntPtr.Zero), "open the shotgun sound");
            try
            {
                SetDeviceVolume(newAlias, volume);
                if (deviceAlias != null)
                    EnsureSuccess(MciSendString("close " + deviceAlias, null, 0, IntPtr.Zero),
                        "close the previous shotgun sound");
            }
            catch (InvalidOperationException)
            {
                MciSendString("close " + newAlias, null, 0, IntPtr.Zero);
                throw;
            }
            deviceAlias = newAlias;
            currentPath = path;
        }

        public void Play()
        {
            if (deviceAlias == null)
                return;
            EnsureSuccess(MciSendString("play " + deviceAlias + " from 0", null, 0, IntPtr.Zero),
                "play the shotgun sound");
        }

        private static void SetDeviceVolume(string alias, int volume)
        {
            EnsureSuccess(MciSendString(
                "setaudio " + alias + " volume to " + (volume * 10).ToString(CultureInfo.InvariantCulture),
                null, 0, IntPtr.Zero), "set the shotgun sound volume");
        }

        private void Close()
        {
            if (deviceAlias == null)
                return;
            EnsureSuccess(MciSendString("close " + deviceAlias, null, 0, IntPtr.Zero),
                "close the previous shotgun sound");
            deviceAlias = null;
            currentPath = null;
        }

        private static void EnsureSuccess(int errorCode, string action)
        {
            if (errorCode == 0)
                return;

            StringBuilder errorText = new StringBuilder(256);
            string description = MciGetErrorString(errorCode, errorText, errorText.Capacity)
                ? errorText.ToString()
                : "multimedia error " + errorCode;
            throw new InvalidOperationException("Could not " + action + ": " + description);
        }

        public void Dispose()
        {
            if (deviceAlias != null)
            {
                MciSendString("close " + deviceAlias, null, 0, IntPtr.Zero);
                deviceAlias = null;
                currentPath = null;
            }
        }
    }

    internal sealed class MouseClickListener : IDisposable
    {
        private const int WhMouseLl = 14;
        private const int WmLButtonDown = 0x0201;
        private readonly LowLevelMouseProc hookProcedure;
        private IntPtr hookHandle;

        private delegate IntPtr LowLevelMouseProc(int code, IntPtr message, IntPtr data);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int hookId, LowLevelMouseProc callback,
            IntPtr moduleHandle, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code,
            IntPtr message, IntPtr data);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        public event EventHandler LeftButtonDown;

        public MouseClickListener()
        {
            hookProcedure = HandleMouseMessage;
        }

        public void SetEnabled(bool enabled)
        {
            if (enabled && hookHandle == IntPtr.Zero)
            {
                hookHandle = SetWindowsHookEx(WhMouseLl, hookProcedure, GetModuleHandle(null), 0);
                if (hookHandle == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error(),
                        "DeskCus could not listen for mouse clicks.");
            }
            else if (!enabled && hookHandle != IntPtr.Zero)
            {
                if (!UnhookWindowsHookEx(hookHandle))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),
                        "DeskCus could not stop listening for mouse clicks.");
                hookHandle = IntPtr.Zero;
            }
        }

        private IntPtr HandleMouseMessage(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && message.ToInt32() == WmLButtonDown)
            {
                EventHandler handler = LeftButtonDown;
                if (handler != null)
                    handler(this, EventArgs.Empty);
            }
            return CallNextHookEx(hookHandle, code, message, data);
        }

        public void Dispose()
        {
            if (hookHandle != IntPtr.Zero)
            {
                if (!UnhookWindowsHookEx(hookHandle))
                    throw new Win32Exception(Marshal.GetLastWin32Error(),
                        "DeskCus could not release its mouse click listener.");
                hookHandle = IntPtr.Zero;
            }
        }
    }

    internal static class ColorValues
    {
        public static Color ParseHex(string value)
        {
            int rgb;
            if (value == null || value.Length != 7 || value[0] != '#' ||
                !Int32.TryParse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                throw new InvalidDataException("A saved color is invalid.");
            return Color.FromArgb((rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff);
        }

        public static string ToHex(Color color)
        {
            return String.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}",
                color.R, color.G, color.B);
        }
    }

    internal static class WindowsSettings
    {
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string ExplorerAdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string DwmKey = @"Software\Microsoft\Windows\DWM";
        private const string ExplorerAccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        private const string SoundSchemesKey = @"AppEvents\Schemes";
        private const int SpiSetDesktopWallpaper = 0x0014;
        private const int SpiGetDesktopWallpaper = 0x0073;
        private const int UpdateIniFile = 0x01;
        private const int SendChange = 0x02;
        private const int WmSettingChange = 0x001A;
        private const int SmtoAbortIfHung = 0x0002;
        private static readonly IntPtr BroadcastWindow = new IntPtr(0xffff);
        private const uint ShcneAssocChanged = 0x08000000;
        private const uint ShcnfIdList = 0x0000;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(int action, int parameter, StringBuilder value, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(int action, int parameter, string value, int flags);

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr window, int message, IntPtr wParam, string lParam,
            int flags, int timeout, out IntPtr result);

        public static string GetTheme()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
            {
                object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                return value != null && Convert.ToInt32(value) == 0 ? "Dark" : "Light";
            }
        }

        public static void SetTheme(string theme)
        {
            if (theme != "Light" && theme != "Dark")
                throw new InvalidDataException("The selected theme is not supported.");

            int value = theme == "Dark" ? 0 : 1;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(PersonalizeKey))
            {
                key.SetValue("AppsUseLightTheme", value, RegistryValueKind.DWord);
                key.SetValue("SystemUsesLightTheme", value, RegistryValueKind.DWord);
            }
            NotifySettingsChanged("ImmersiveColorSet");
        }

        public static string GetWallpaper()
        {
            StringBuilder path = new StringBuilder(32768);
            if (!SystemParametersInfo(SpiGetDesktopWallpaper, path.Capacity, path, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return path.ToString();
        }

        public static void SetWallpaper(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("The selected wallpaper file could not be found.", path);
            if (!SystemParametersInfo(SpiSetDesktopWallpaper, 0, path, UpdateIniFile | SendChange))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public static bool GetDesktopIconsVisible()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ExplorerAdvancedKey))
            {
                object value = key == null ? null : key.GetValue("HideIcons");
                return value == null || Convert.ToInt32(value) == 0;
            }
        }

        public static void SetDesktopIconsVisible(bool visible)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ExplorerAdvancedKey))
                key.SetValue("HideIcons", visible ? 0 : 1, RegistryValueKind.DWord);
            SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero);
            NotifySettingsChanged("ShellState");
        }

        public static int GetTaskbarAlignment()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ExplorerAdvancedKey))
            {
                object value = key == null ? null : key.GetValue("TaskbarAl");
                return value == null || Convert.ToInt32(value) != 0 ? 1 : 0;
            }
        }

        public static void SetTaskbarAlignment(int alignment)
        {
            if (alignment != 0 && alignment != 1)
                throw new InvalidDataException("The selected taskbar alignment is not supported.");

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ExplorerAdvancedKey))
                key.SetValue("TaskbarAl", alignment, RegistryValueKind.DWord);
            NotifySettingsChanged("Taskbar");
        }

        public static Color GetTaskbarAccentColor()
        {
            object value = null;
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ExplorerAccentKey))
                if (key != null)
                    value = key.GetValue("AccentColorMenu");
            if (value == null)
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(DwmKey))
                    if (key != null)
                        value = key.GetValue("AccentColor");
            }

            if (value == null)
                return Color.FromArgb(0, 120, 212);

            uint packed = unchecked((uint)Convert.ToInt32(value));
            return Color.FromArgb(
                (int)(packed & 0xff),
                (int)((packed >> 8) & 0xff),
                (int)((packed >> 16) & 0xff));
        }

        public static bool GetTaskbarAccentEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(PersonalizeKey))
            {
                object value = key == null ? null : key.GetValue("ColorPrevalence");
                return value != null && Convert.ToInt32(value) != 0;
            }
        }

        public static void SetTaskbarAccent(Color color, bool enabled)
        {
            uint packed = 0xff000000u |
                ((uint)color.B << 16) |
                ((uint)color.G << 8) |
                color.R;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(DwmKey))
                key.SetValue("AccentColor", unchecked((int)packed), RegistryValueKind.DWord);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ExplorerAccentKey))
            {
                key.SetValue("AccentColorMenu", unchecked((int)packed), RegistryValueKind.DWord);
                key.SetValue("StartColorMenu", unchecked((int)packed), RegistryValueKind.DWord);
            }
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(PersonalizeKey))
                key.SetValue("ColorPrevalence", enabled ? 1 : 0, RegistryValueKind.DWord);
            NotifySettingsChanged("ImmersiveColorSet");
        }

        public static bool GetSoundsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SoundSchemesKey))
            {
                object value = key == null ? null : key.GetValue("");
                return !String.Equals(Convert.ToString(value), ".None", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SetSoundsEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SoundSchemesKey))
                key.SetValue("", enabled ? ".Default" : ".None", RegistryValueKind.String);
            NotifySettingsChanged("AppEvents");
        }

        public static bool GetLaunchAtSignIn()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue("DeskCus") != null;
        }

        public static void SetLaunchAtSignIn(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null)
                        throw new IOException("Windows could not open the current-user startup settings.");
                    key.SetValue("DeskCus", "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key != null)
                        key.DeleteValue("DeskCus", false);
            }
        }

        private static void NotifySettingsChanged(string section)
        {
            IntPtr result;
            SendMessageTimeout(BroadcastWindow, WmSettingChange, IntPtr.Zero, section,
                SmtoAbortIfHung, 1000, out result);
        }
    }

    internal sealed class BrandHeader : Panel
    {
        public BrandHeader()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0)
                return;
            using (LinearGradientBrush brush = new LinearGradientBrush(
                ClientRectangle, Color.FromArgb(25, 34, 55), Color.FromArgb(50, 62, 111),
                LinearGradientMode.Horizontal))
                e.Graphics.FillRectangle(brush, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush logoBackground = new SolidBrush(Color.FromArgb(79, 91, 213)))
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush subtitle = new SolidBrush(Color.FromArgb(199, 207, 225)))
            using (Font logoFont = new Font("Segoe UI Semibold", 23F))
            using (Font titleFont = new Font("Segoe UI Semibold", 22F))
            using (Font subtitleFont = new Font("Segoe UI Semibold", 8.5F))
            using (StringFormat centered = new StringFormat())
            {
                Rectangle logo = new Rectangle(27, 24, 52, 52);
                e.Graphics.FillRectangle(logoBackground, logo);
                centered.Alignment = StringAlignment.Center;
                centered.LineAlignment = StringAlignment.Center;
                e.Graphics.DrawString("D", logoFont, white, logo, centered);
                e.Graphics.DrawString("DeskCus", titleFont, white, new PointF(94, 17));
                e.Graphics.DrawString("PERSONALIZE YOUR WINDOWS", subtitleFont, subtitle, new PointF(96, 59));
            }
        }
    }

    internal sealed class CatFollowerOverlay : Form
    {
        private enum CatMotion
        {
            Sitting,
            Licking,
            Walking,
            Running
        }

        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int CatFrameSize = 300;
        private static readonly Random MeowRandom = new Random();
        private static readonly Bitmap CatSilhouette = LoadCatSilhouette();
        private static readonly Bitmap CatBodyAtlas = LoadCatBitmap("DeskCus.CatBodyAtlas.png");
        private static readonly Bitmap CatCollarAtlas = LoadCatBitmap("DeskCus.CatCollarAtlas.png");
        private static readonly Bitmap CatBellAtlas = LoadCatBitmap("DeskCus.CatBellAtlas.png");
        private static readonly Bitmap CatGroomBody = LoadCatBitmap("DeskCus.CatGroomBody.png");
        private static readonly Bitmap CatGroomShade = LoadCatBitmap("DeskCus.CatGroomShade.png");
        private static readonly Bitmap CatGroomCollar = LoadCatBitmap("DeskCus.CatGroomCollar.png");
        private static readonly Bitmap CatGroomBell = LoadCatBitmap("DeskCus.CatGroomBell.png");
        private static readonly Bitmap CatGroomPink = LoadCatBitmap("DeskCus.CatGroomPink.png");
        private static readonly Bitmap CatGroomEye = LoadCatBitmap("DeskCus.CatGroomEye.png");
        private readonly Timer timer;
        private MemoryStream meowWave;
        private SoundPlayer meowPlayer;
        private Color furColor;
        private Color collarColor;
        private string accessory;
        private int catSize;
        private int followSpeed;
        private int meowVolume = 30;
        private bool meowEnabled;
        private bool riderEnabled;
        private string shotgunMode;
        private float catX;
        private float catY;
        private Point mousePosition;
        private DateTime lastFrame;
        private DateTime lastPointerMovement;
        private DateTime nextMeow;
        private DateTime meowingUntil;
        private DateTime firingUntil;
        private float animationPhase;
        private CatMotion motion = CatMotion.Sitting;

        public CatFollowerOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Magenta;
            TransparencyKey = Color.Magenta;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);

            timer = new Timer();
            timer.Interval = 16;
            timer.Tick += FollowCursor;
            meowWave = CreateMeowWave(meowVolume);
            meowPlayer = new SoundPlayer(meowWave);
            meowPlayer.Load();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
                return parameters;
            }
        }

        public void SetSettings(CatSettings settings)
        {
            furColor = ColorValues.ParseHex(settings.FurColor);
            collarColor = ColorValues.ParseHex(settings.CollarColor);
            accessory = settings.Accessory;
            catSize = settings.Size;
            followSpeed = settings.FollowSpeed;
            meowEnabled = settings.MeowEnabled;
            riderEnabled = settings.CatRiderEnabled;
            shotgunMode = settings.ShotgunMode;
            if (meowVolume != settings.MeowVolume)
                SetMeowVolume(settings.MeowVolume);

            if (settings.Enabled)
                StartFollowing();
            else
                StopFollowing();
        }

        public void Fire()
        {
            if (Visible && riderEnabled && shotgunMode == "Carried by character")
            {
                firingUntil = DateTime.UtcNow.AddMilliseconds(140);
                Invalidate();
            }
        }

        private void StartFollowing()
        {
            mousePosition = Cursor.Position;
            catX = mousePosition.X + catSize * 0.9f;
            catY = mousePosition.Y + catSize * 0.36f;
            UpdateSpriteBounds();
            lastFrame = DateTime.UtcNow;
            lastPointerMovement = lastFrame;
            nextMeow = meowEnabled ? NextMeowTime() : DateTime.MaxValue;
            motion = CatMotion.Sitting;
            if (!Visible)
                Show();
            timer.Start();
            Invalidate();
        }

        private void StopFollowing()
        {
            timer.Stop();
            meowingUntil = DateTime.MinValue;
            if (Visible)
                Hide();
        }

        private void FollowCursor(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double elapsed = Math.Max(0.001, Math.Min(0.1, (now - lastFrame).TotalSeconds));
            lastFrame = now;
            Point previousMouse = mousePosition;
            mousePosition = Cursor.Position;
            int mouseDx = mousePosition.X - previousMouse.X;
            int mouseDy = mousePosition.Y - previousMouse.Y;
            if (mouseDx * mouseDx + mouseDy * mouseDy > 4)
                lastPointerMovement = now;

            float targetX = mousePosition.X + catSize * 0.9f;
            float targetY = mousePosition.Y + catSize * 0.36f;
            float previousX = catX;
            float previousY = catY;
            float smoothing = 0.07f + followSpeed * 0.035f;
            catX += (targetX - catX) * smoothing;
            catY += (targetY - catY) * smoothing;
            UpdateSpriteBounds();
            float dx = catX - previousX;
            float dy = catY - previousY;
            float catSpeed = (float)(Math.Sqrt(dx * dx + dy * dy) / elapsed);
            motion = ResolveMotion(catSpeed, now - lastPointerMovement);

            animationPhase += (float)(elapsed *
                (motion == CatMotion.Running ? 17 : motion == CatMotion.Walking ? 9 : motion == CatMotion.Licking ? 7 : 2));
            if (meowEnabled && (motion == CatMotion.Sitting || motion == CatMotion.Licking) && now >= nextMeow)
            {
                meowingUntil = now.AddMilliseconds(850);
                meowPlayer.Play();
                nextMeow = NextMeowTime();
            }
            Invalidate();
        }

        private static CatMotion ResolveMotion(float speed, TimeSpan idleFor)
        {
            if (speed > 120)
                return CatMotion.Running;
            if (idleFor >= TimeSpan.FromSeconds(3))
                return CatMotion.Licking;
            if (speed > 16 || idleFor < TimeSpan.FromSeconds(1.1))
                return CatMotion.Walking;
            return CatMotion.Sitting;
        }

        private static DateTime NextMeowTime()
        {
            return DateTime.UtcNow.AddSeconds(MeowRandom.Next(45, 91));
        }

        private static Bitmap LoadCatSilhouette()
        {
            return LoadCatBitmap("DeskCus.CatSilhouette.png");
        }

        private static Bitmap LoadCatBitmap(string resourceName)
        {
            using (Stream stream = typeof(CatFollowerOverlay).Assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("An embedded cat sprite is missing: " + resourceName);
                using (Bitmap image = new Bitmap(stream))
                    return new Bitmap(image);
            }
        }

        private void SetMeowVolume(int volume)
        {
            meowPlayer.Stop();
            meowPlayer.Dispose();
            meowWave.Dispose();
            meowVolume = volume;
            meowWave = CreateMeowWave(meowVolume);
            meowPlayer = new SoundPlayer(meowWave);
            meowPlayer.Load();
        }

        private static MemoryStream CreateMeowWave(int volume)
        {
            const int sampleRate = 22050;
            const double duration = 0.82;
            int sampleCount = (int)(sampleRate * duration);
            MemoryStream stream = new MemoryStream(44 + sampleCount * 2);
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + sampleCount * 2);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(sampleCount * 2);

                double phase = 0;
                for (int i = 0; i < sampleCount; i++)
                {
                    double time = (double)i / sampleRate;
                    double progress = time / duration;
                    double frequency = progress < 0.34
                        ? 440 + 390 * Math.Sin(progress / 0.34 * Math.PI / 2)
                        : 830 - 420 * ((progress - 0.34) / 0.66);
                    frequency += 8 * Math.Sin(time * Math.PI * 10);
                    phase += Math.PI * 2 * frequency / sampleRate;
                    double attack = Math.Min(1, time / 0.045);
                    double release = Math.Min(1, (duration - time) / 0.19);
                    double envelope = Math.Max(0, attack * release) * (0.9 + 0.1 * Math.Sin(time * Math.PI * 5));
                    double voice = Math.Sin(phase) + 0.36 * Math.Sin(phase * 2) + 0.14 * Math.Sin(phase * 3);
                    short sample = (short)(Math.Max(-1, Math.Min(1, voice * envelope * 0.72)) * 15000 * volume / 100);
                    writer.Write(sample);
                }
            }
            stream.Position = 0;
            return stream;
        }

        private void UpdateSpriteBounds()
        {
            int width = (int)(catSize * 1.8f);
            int height = width;
            Bounds = new Rectangle(
                (int)(catX - width / 2f),
                (int)(catY - height / 2f),
                width, height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Magenta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            GraphicsState state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TranslateTransform(catX - Left, catY - Top);
            if (Cursor.Position.X < catX)
                e.Graphics.ScaleTransform(-1f, 1f);
            DrawCat(e.Graphics, DateTime.UtcNow < meowingUntil);
            e.Graphics.Restore(state);
        }

        private void DrawCat(Graphics graphics, bool meowing)
        {
            int frame = motion == CatMotion.Running
                ? 1
                : motion == CatMotion.Sitting || motion == CatMotion.Licking
                    ? 2
                    : ((int)Math.Floor(animationPhase / Math.PI) % 2 == 0 ? 0 : 3);
            float spriteSize = catSize * 1.45f;
            float bounce = motion == CatMotion.Running
                ? (float)Math.Abs(Math.Sin(animationPhase * 2)) * catSize * 0.035f
                : motion == CatMotion.Walking
                    ? (float)Math.Sin(animationPhase * 2) * catSize * 0.012f
                    : motion == CatMotion.Licking
                        ? (float)Math.Sin(animationPhase * 2) * catSize * 0.008f
                        : 0;
            int drawSize = (int)Math.Round(spriteSize);
            Rectangle destination = new Rectangle(-drawSize / 2, -drawSize / 2, drawSize, drawSize);
            GraphicsState state = graphics.Save();
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.TranslateTransform(0, bounce);
            if (motion == CatMotion.Licking)
            {
                using (ImageAttributes bodyTint = CreateTintAttributes(furColor))
                using (ImageAttributes shadeTint = CreateTintAttributes(CreateGroomingShadeColor(furColor)))
                using (ImageAttributes collarTint = CreateTintAttributes(collarColor))
                using (ImageAttributes bellTint = CreateTintAttributes(Color.FromArgb(245, 184, 48)))
                using (ImageAttributes pinkTint = CreateTintAttributes(Color.FromArgb(243, 129, 155)))
                using (ImageAttributes eyeTint = CreateTintAttributes(Color.White))
                {
                    graphics.DrawImage(CatGroomBody, destination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, bodyTint);
                    graphics.DrawImage(CatGroomShade, destination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, shadeTint);
                    graphics.DrawImage(CatGroomCollar, destination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, collarTint);
                    graphics.DrawImage(CatGroomBell, destination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, bellTint);
                    Rectangle tongueDestination = destination;
                    tongueDestination.Offset(0,
                        (int)Math.Round(Math.Sin(animationPhase * 3.2f) * drawSize / CatFrameSize * 3));
                    graphics.DrawImage(CatGroomPink, tongueDestination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, pinkTint);
                    graphics.DrawImage(CatGroomEye, destination,
                        0, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, eyeTint);
                }
            }
            else
            {
                using (ImageAttributes bodyTint = CreateTintAttributes(furColor))
                using (ImageAttributes collarTint = CreateTintAttributes(collarColor))
                using (ImageAttributes bellTint = CreateTintAttributes(Color.FromArgb(245, 184, 48)))
                {
                    graphics.DrawImage(CatBodyAtlas, destination,
                        frame * CatFrameSize, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, bodyTint);
                    graphics.DrawImage(CatCollarAtlas, destination,
                        frame * CatFrameSize, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, collarTint);
                    graphics.DrawImage(CatBellAtlas, destination,
                        frame * CatFrameSize, 0, CatFrameSize, CatFrameSize, GraphicsUnit.Pixel, bellTint);
                }
            }

            if (accessory != "None" && accessory != "Bell")
                DrawAtlasAccessory(graphics, frame, spriteSize, collarColor, accessory);

            if (riderEnabled)
            {
                int riderSize = catSize;
                int riderX = -(int)Math.Round(catSize * 0.08f);
                Rectangle rider = new Rectangle(
                    riderX - riderSize / 2,
                    (int)Math.Round(-catSize * 0.35f - riderSize / 2f),
                    riderSize,
                    riderSize);
                CharacterSprites.DrawFrame(graphics, 6, rider);
                if (shotgunMode == "Carried by character")
                {
                    int shotgunSize = (int)Math.Round(catSize * 1.15f);
                    Rectangle shotgun = new Rectangle(
                        -shotgunSize / 2,
                        (int)Math.Round(-catSize * 0.43f - shotgunSize / 2f),
                        shotgunSize,
                        shotgunSize);
                    CharacterSprites.DrawShotgun(graphics, shotgun);
                    if (DateTime.UtcNow < firingUntil)
                    {
                        int flashSize = (int)Math.Round(catSize * 0.55f);
                        int muzzleX = (int)Math.Round(shotgunSize * 0.43f);
                        int muzzleY = (int)Math.Round(-catSize * 0.43f);
                        CharacterSprites.DrawMuzzleFlash(graphics,
                            new Rectangle(muzzleX, muzzleY - flashSize / 2, flashSize, flashSize));
                    }
                }
            }

            if (motion != CatMotion.Licking && meowing)
            {
                using (SolidBrush mouth = new SolidBrush(Color.FromArgb(230, 105, 130)))
                {
                    PointF mouthPoint = AtlasPoint(239, 118, spriteSize);
                    graphics.FillEllipse(mouth, mouthPoint.X, mouthPoint.Y,
                        8 * spriteSize / CatFrameSize, 6 * spriteSize / CatFrameSize);
                }
            }
            graphics.Restore(state);
        }

        private static Color CreateGroomingShadeColor(Color color)
        {
            int luminance = (color.R * 299 + color.G * 587 + color.B * 114) / 1000;
            int adjustment = luminance < 96 ? 72 : -62;
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, color.R + adjustment)),
                Math.Max(0, Math.Min(255, color.G + adjustment)),
                Math.Max(0, Math.Min(255, color.B + adjustment)));
        }

        private static ImageAttributes CreateTintAttributes(Color color)
        {
            ImageAttributes attributes = new ImageAttributes();
            float red = color.R / 255f;
            float green = color.G / 255f;
            float blue = color.B / 255f;
            attributes.SetColorMatrix(new ColorMatrix(new float[][]
            {
                new float[] { red, 0, 0, 0, 0 },
                new float[] { 0, green, 0, 0, 0 },
                new float[] { 0, 0, blue, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { 0, 0, 0, 0, 1 }
            }));
            return attributes;
        }

        private static PointF AtlasPoint(float x, float y, float spriteSize)
        {
            return new PointF(
                (x / CatFrameSize - 0.5f) * spriteSize,
                (y / CatFrameSize - 0.5f) * spriteSize);
        }

        private static void FillAtlasSegment(Graphics graphics, Brush brush, float spriteSize,
            float startX, float startY, float endX, float endY, float startWidth, float endWidth)
        {
            float dx = endX - startX;
            float dy = endY - startY;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f)
                return;
            float normalX = -dy / length;
            float normalY = dx / length;
            PointF[] segment = new PointF[]
            {
                AtlasPoint(startX + normalX * startWidth / 2f, startY + normalY * startWidth / 2f, spriteSize),
                AtlasPoint(endX + normalX * endWidth / 2f, endY + normalY * endWidth / 2f, spriteSize),
                AtlasPoint(endX - normalX * endWidth / 2f, endY - normalY * endWidth / 2f, spriteSize),
                AtlasPoint(startX - normalX * startWidth / 2f, startY - normalY * startWidth / 2f, spriteSize)
            };
            graphics.FillPolygon(brush, segment);
        }

        private static void DrawAtlasAccessory(Graphics graphics, int frame, float spriteSize,
            Color color, string accessory)
        {
            float x = frame == 2 ? 205 : 218;
            float y = frame == 2 ? 141 : 151;
            PointF center = AtlasPoint(x, y, spriteSize);
            float scale = spriteSize / CatFrameSize;
            using (SolidBrush accent = new SolidBrush(color))
            {
                if (accessory == "Bow")
                {
                    graphics.FillEllipse(accent, center.X - 5 * scale, center.Y, 6 * scale, 5 * scale);
                    graphics.FillEllipse(accent, center.X + 1 * scale, center.Y, 6 * scale, 5 * scale);
                }
                else if (accessory == "Flower")
                {
                    graphics.FillEllipse(accent, center.X - 2 * scale, center.Y - 4 * scale, 4 * scale, 4 * scale);
                    graphics.FillEllipse(accent, center.X - 5 * scale, center.Y - 1 * scale, 4 * scale, 4 * scale);
                    graphics.FillEllipse(accent, center.X + 1 * scale, center.Y - 1 * scale, 4 * scale, 4 * scale);
                    graphics.FillEllipse(accent, center.X - 2 * scale, center.Y + 2 * scale, 4 * scale, 4 * scale);
                }
            }
        }

        private void DrawProceduralCat(Graphics graphics, bool meowing)
        {
            float spriteHeight = catSize * 1.45f;
            float spriteWidth = spriteHeight * CatSilhouette.Width / CatSilhouette.Height;
            float bounce = motion == CatMotion.Running
                ? (float)Math.Abs(Math.Sin(animationPhase * 2)) * catSize * 0.035f
                : motion == CatMotion.Walking
                    ? (float)Math.Sin(animationPhase * 2) * catSize * 0.015f
                    : motion == CatMotion.Licking
                        ? (float)Math.Sin(animationPhase * 2) * catSize * 0.008f
                        : 0;
            float scaleX = spriteWidth / CatSilhouette.Width;
            float scaleY = spriteHeight / CatSilhouette.Height;
            bool sitting = motion == CatMotion.Sitting || motion == CatMotion.Licking;
            float stride = (float)Math.Sin(animationPhase) * (motion == CatMotion.Running ? 20 : 12);
            float liftA = Math.Max(0, (float)Math.Sin(animationPhase * 2)) *
                (motion == CatMotion.Running ? 12 : 5);
            float liftB = Math.Max(0, (float)Math.Sin(animationPhase * 2 + Math.PI)) *
                (motion == CatMotion.Running ? 12 : 5);
            GraphicsState state = graphics.Save();
            graphics.SmoothingMode = SmoothingMode.None;
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.TranslateTransform(0, bounce);
            using (SolidBrush fur = new SolidBrush(furColor))
            {
                if (sitting)
                {
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        27, 171, 33, 190, 48, 199, 41, 199, 19, scaleX, scaleY);
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        72, 171, 79, 190, 98, 201, 90, 201, 20, scaleX, scaleY);
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        127, 171, 128, 191, 128, 212, 118, 212, 18, scaleX, scaleY);
                    if (motion != CatMotion.Licking)
                        DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                            166, 171, 166, 191, 166, 212, 157, 212, 18, scaleX, scaleY);
                }
                else
                {
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        27, 171, 40 - stride, 190, 22 - stride, 213 - liftA, 5 - stride, 226 - liftA, 20, scaleX, scaleY);
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        72, 171, 59 + stride, 190, 82 + stride, 212 - liftB, 74 + stride, 225 - liftB, 20, scaleX, scaleY);
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        127, 171, 140 - stride, 190, 121 - stride, 213 - liftB, 113 - stride, 226 - liftB, 19, scaleX, scaleY);
                    DrawLeg(graphics, fur, spriteWidth, spriteHeight,
                        166, 171, 153 + stride, 190, 183 + stride, 213 - liftA, 180 + stride, 226 - liftA, 21, scaleX, scaleY);
                }
            }

            if (sitting)
            {
                PointF rump = SpritePoint(23, 150, spriteWidth, spriteHeight);
                using (SolidBrush fur = new SolidBrush(furColor))
                    graphics.FillEllipse(fur, rump.X, rump.Y, 72 * scaleX, 46 * scaleY);
            }

            using (ImageAttributes attributes = new ImageAttributes())
            {
                float red = furColor.R / 255f;
                float green = furColor.G / 255f;
                float blue = furColor.B / 255f;
                attributes.SetColorMatrix(new ColorMatrix(new float[][]
                {
                    new float[] { red, 0, 0, 0, 0 },
                    new float[] { 0, green, 0, 0, 0 },
                    new float[] { 0, 0, blue, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { 0, 0, 0, 0, 1 }
                }));
                Rectangle destination = new Rectangle(
                    -(int)Math.Round(spriteWidth / 2f),
                    -(int)Math.Round(spriteHeight / 2f),
                    (int)Math.Round(spriteWidth),
                    (int)Math.Round(spriteHeight * 180f / CatSilhouette.Height));
                graphics.DrawImage(CatSilhouette, destination, 0, 0,
                    CatSilhouette.Width, 180, GraphicsUnit.Pixel, attributes);
            }

            if (accessory != "None")
            {
                using (SolidBrush accent = new SolidBrush(collarColor))
                {
                    float x = -spriteWidth / 2f + CatSilhouette.Width * 0.69f * scaleX;
                    float y = -spriteHeight / 2f + CatSilhouette.Height * 0.48f * scaleY;
                    graphics.FillRectangle(accent, x, y, 7 * scaleX, 3 * scaleY);
                    if (accessory == "Bow")
                    {
                        graphics.FillRectangle(accent, x - 3 * scaleX, y - 2 * scaleY, 3 * scaleX, 3 * scaleY);
                        graphics.FillRectangle(accent, x + 7 * scaleX, y - 2 * scaleY, 3 * scaleX, 3 * scaleY);
                    }
                    else if (accessory == "Bell")
                        graphics.FillEllipse(accent, x + 2 * scaleX, y + 3 * scaleY, 3 * scaleX, 3 * scaleY);
                    else if (accessory == "Flower")
                        graphics.FillEllipse(accent, x + 2 * scaleX, y - 4 * scaleY, 4 * scaleX, 4 * scaleY);
                }
            }

            if (motion == CatMotion.Licking)
            {
                Color groomingColor = Color.FromArgb(
                    Math.Min(255, furColor.R + 42),
                    Math.Min(255, furColor.G + 42),
                    Math.Min(255, furColor.B + 42));
                float pawLift = (float)Math.Sin(animationPhase * 2.4f) * 5;
                using (SolidBrush groomingBrush = new SolidBrush(groomingColor))
                using (SolidBrush tongue = new SolidBrush(Color.FromArgb(230, 105, 130)))
                {
                    FillLimbSegment(graphics, groomingBrush, spriteWidth, spriteHeight,
                        166, 171, 180, 151 - pawLift, 18, 14);
                    FillLimbSegment(graphics, groomingBrush, spriteWidth, spriteHeight,
                        180, 151 - pawLift, 199, 128 - pawLift, 14, 10);
                    PointF pawPoint = SpritePoint(196, 120 - pawLift, spriteWidth, spriteHeight);
                    graphics.FillRectangle(groomingBrush, pawPoint.X, pawPoint.Y, 17 * scaleX, 12 * scaleY);
                    PointF toe = SpritePoint(208, 119 - pawLift, spriteWidth, spriteHeight);
                    graphics.FillRectangle(groomingBrush, toe.X, toe.Y, 7 * scaleX, 5 * scaleY);
                    if (Math.Sin(animationPhase * 3.2f) > 0.1)
                    {
                        PointF tonguePoint = SpritePoint(223, 114, spriteWidth, spriteHeight);
                        graphics.FillRectangle(tongue, tonguePoint.X, tonguePoint.Y, 7 * scaleX, 5 * scaleY);
                    }
                }
            }
            else if (meowing)
            {
                using (SolidBrush mouth = new SolidBrush(Color.FromArgb(230, 105, 130)))
                {
                    PointF mouthPoint = SpritePoint(221, 115, spriteWidth, spriteHeight);
                    graphics.FillEllipse(mouth, mouthPoint.X, mouthPoint.Y, 8 * scaleX, 6 * scaleY);
                }
            }
            graphics.Restore(state);
        }

        private static PointF SpritePoint(float x, float y, float width, float height)
        {
            return new PointF(
                (x / CatSilhouette.Width - 0.5f) * width,
                (y / CatSilhouette.Height - 0.5f) * height);
        }

        private static void DrawLeg(Graphics graphics, Brush fur,
            float width, float height, float hipX, float hipY, float kneeX, float kneeY,
            float ankleX, float ankleY, float pawX, float pawY, float pawWidth,
            float scaleX, float scaleY)
        {
            FillLimbSegment(graphics, fur, width, height,
                hipX, hipY, kneeX, kneeY, 20, 15);
            FillLimbSegment(graphics, fur, width, height,
                kneeX, kneeY, ankleX, ankleY, 15, 10);
            FillLimbSegment(graphics, fur, width, height,
                ankleX, ankleY, pawX + pawWidth / 2f, pawY + 4, 10, 12);
            PointF paw = SpritePoint(pawX, pawY, width, height);
            graphics.FillRectangle(fur, paw.X, paw.Y, pawWidth * scaleX, 10 * scaleY);
        }

        private static void FillLimbSegment(Graphics graphics, Brush brush,
            float width, float height, float startX, float startY, float endX, float endY,
            float startWidth, float endWidth)
        {
            float dx = endX - startX;
            float dy = endY - startY;
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f)
                return;
            float normalX = -dy / length;
            float normalY = dx / length;
            PointF[] segment = new PointF[]
            {
                SpritePoint(startX + normalX * startWidth / 2f, startY + normalY * startWidth / 2f, width, height),
                SpritePoint(endX + normalX * endWidth / 2f, endY + normalY * endWidth / 2f, width, height),
                SpritePoint(endX - normalX * endWidth / 2f, endY - normalY * endWidth / 2f, width, height),
                SpritePoint(startX - normalX * startWidth / 2f, startY - normalY * startWidth / 2f, width, height)
            };
            graphics.FillPolygon(brush, segment);
        }

        private void DrawPixelCatLegacy(Graphics graphics, bool meowing)
        {
            float cell = catSize / 16f;
            bool sitting = motion == CatMotion.Sitting || motion == CatMotion.Licking;
            bool licking = motion == CatMotion.Licking;
            bool running = motion == CatMotion.Running;
            int stride = sitting ? 0 : (int)Math.Round(Math.Sin(animationPhase) * (running ? 2 : 1));
            int tailLift = (int)Math.Round(Math.Sin(animationPhase * (sitting ? 1.2 : 2.0)));
            Color shadeColor = Color.FromArgb(
                Math.Max(0, furColor.R - 58),
                Math.Max(0, furColor.G - 58),
                Math.Max(0, furColor.B - 58));
            Color lightColor = Color.FromArgb(
                Math.Min(255, furColor.R + 35),
                Math.Min(255, furColor.G + 35),
                Math.Min(255, furColor.B + 35));

            using (SolidBrush fur = new SolidBrush(furColor))
            using (SolidBrush shade = new SolidBrush(shadeColor))
            using (SolidBrush highlight = new SolidBrush(lightColor))
            using (SolidBrush innerEar = new SolidBrush(Color.FromArgb(231, 145, 153)))
            using (SolidBrush muzzle = new SolidBrush(Color.FromArgb(248, 224, 190)))
            using (SolidBrush eye = new SolidBrush(Color.FromArgb(60, 49, 37)))
            using (SolidBrush iris = new SolidBrush(Color.FromArgb(145, 183, 91)))
            using (SolidBrush eyeShine = new SolidBrush(Color.White))
            using (SolidBrush nose = new SolidBrush(Color.FromArgb(213, 100, 120)))
            using (SolidBrush collar = new SolidBrush(collarColor))
            using (SolidBrush whiskers = new SolidBrush(Color.FromArgb(83, 69, 61)))
            {
                GraphicsState state = graphics.Save();
                graphics.SmoothingMode = SmoothingMode.None;
                graphics.PixelOffsetMode = PixelOffsetMode.None;
                graphics.TranslateTransform(-12 * cell, -8 * cell);

                DrawPixel(graphics, shade, cell, 2, 1 - tailLift);
                DrawPixel(graphics, shade, cell, 3, 1 - tailLift);
                DrawPixel(graphics, shade, cell, 2, 2 - tailLift);
                DrawPixel(graphics, shade, cell, 3, 2 - tailLift);
                DrawPixel(graphics, shade, cell, 3, 3 - tailLift);
                DrawPixel(graphics, shade, cell, 3, 4 - tailLift);
                DrawPixel(graphics, shade, cell, 4, 5 - tailLift);
                DrawPixel(graphics, shade, cell, 4, 6 - tailLift);
                DrawPixel(graphics, shade, cell, 5, 7);
                DrawPixel(graphics, shade, cell, 6, 8);
                DrawPixel(graphics, fur, cell, 3, 2 - tailLift);
                DrawPixel(graphics, fur, cell, 3, 3 - tailLift);
                DrawPixel(graphics, fur, cell, 4, 6 - tailLift);
                DrawPixel(graphics, fur, cell, 5, 8);
                DrawPixel(graphics, fur, cell, 6, 8);

                if (sitting)
                {
                    DrawRun(graphics, shade, cell, 6, 9, 15);
                    DrawRun(graphics, shade, cell, 7, 7, 17);
                    DrawRun(graphics, shade, cell, 8, 6, 17);
                    DrawRun(graphics, shade, cell, 9, 6, 17);
                    DrawRun(graphics, shade, cell, 10, 7, 16);
                    DrawRun(graphics, shade, cell, 11, 9, 15);
                    DrawRun(graphics, fur, cell, 7, 8, 16);
                    DrawRun(graphics, fur, cell, 8, 7, 16);
                    DrawRun(graphics, fur, cell, 9, 7, 16);
                    DrawRun(graphics, fur, cell, 10, 8, 15);
                }
                else
                {
                    DrawRun(graphics, shade, cell, 6, 9, 15);
                    DrawRun(graphics, shade, cell, 7, 6, 17);
                    DrawRun(graphics, shade, cell, 8, 5, 18);
                    DrawRun(graphics, shade, cell, 9, 5, 18);
                    DrawRun(graphics, shade, cell, 10, 6, 17);
                    DrawRun(graphics, fur, cell, 7, 7, 16);
                    DrawRun(graphics, fur, cell, 8, 6, 17);
                    DrawRun(graphics, fur, cell, 9, 6, 17);
                    DrawRun(graphics, fur, cell, 10, 7, 16);
                    DrawPixel(graphics, shade, cell, 8, 7);
                    DrawPixel(graphics, shade, cell, 10, 7);
                    DrawPixel(graphics, shade, cell, 12, 7);
                    DrawPixel(graphics, shade, cell, 14, 7);
                    DrawPixel(graphics, highlight, cell, 9, 6);
                    DrawPixel(graphics, highlight, cell, 10, 6);
                }

                if (sitting)
                {
                    DrawPixel(graphics, shade, cell, 8, 10);
                    DrawPixel(graphics, shade, cell, 9, 11);
                    DrawPixel(graphics, shade, cell, 12, 11);
                    DrawPixel(graphics, shade, cell, 14, 10);
                    DrawRun(graphics, fur, cell, 12, 7, 10);
                    DrawRun(graphics, fur, cell, 12, 12, 15);
                    DrawRun(graphics, fur, cell, 13, 8, 10);
                    DrawRun(graphics, fur, cell, 13, 12, 15);
                }
                else
                {
                    int hindFar = 5 - stride;
                    int hindNear = 8 + stride;
                    int frontFar = 13 + stride;
                    int frontNear = 16 - stride;
                    DrawPixel(graphics, shade, cell, hindFar, 10);
                    DrawPixel(graphics, shade, cell, hindFar, 11);
                    DrawPixel(graphics, shade, cell, hindFar - 1, 12);
                    DrawPixel(graphics, shade, cell, hindFar - 1, 13);
                    DrawPixel(graphics, shade, cell, hindNear, 10);
                    DrawPixel(graphics, shade, cell, hindNear, 11);
                    DrawPixel(graphics, shade, cell, hindNear + 1, 12);
                    DrawPixel(graphics, shade, cell, hindNear + 1, 13);
                    DrawPixel(graphics, fur, cell, frontFar, 10);
                    DrawPixel(graphics, fur, cell, frontFar, 11);
                    DrawPixel(graphics, fur, cell, frontFar + 1, 12);
                    DrawPixel(graphics, fur, cell, frontFar + 1, 13);
                    DrawPixel(graphics, fur, cell, frontNear, 10);
                    DrawPixel(graphics, fur, cell, frontNear, 11);
                    DrawPixel(graphics, fur, cell, frontNear - 1, 12);
                    DrawPixel(graphics, fur, cell, frontNear - 1, 13);
                    DrawPixel(graphics, shade, cell, hindFar - 1, 14);
                    DrawPixel(graphics, shade, cell, hindNear + 1, 14);
                    DrawPixel(graphics, fur, cell, frontFar + 1, 14);
                    DrawPixel(graphics, fur, cell, frontNear - 1, 14);
                }

                DrawPixel(graphics, shade, cell, 14, 1);
                DrawRun(graphics, shade, cell, 2, 13, 15);
                DrawRun(graphics, innerEar, cell, 2, 14, 14);
                DrawRun(graphics, shade, cell, 2, 17, 18);
                DrawRun(graphics, innerEar, cell, 3, 17, 17);

                DrawRun(graphics, shade, cell, 3, 13, 18);
                DrawRun(graphics, shade, cell, 4, 12, 19);
                DrawRun(graphics, shade, cell, 5, 12, 20);
                DrawRun(graphics, shade, cell, 6, 12, 20);
                DrawRun(graphics, shade, cell, 7, 13, 20);
                DrawRun(graphics, shade, cell, 8, 14, 19);
                DrawRun(graphics, shade, cell, 9, 15, 18);
                DrawRun(graphics, fur, cell, 3, 14, 18);
                DrawRun(graphics, fur, cell, 4, 13, 19);
                DrawRun(graphics, fur, cell, 5, 13, 19);
                DrawRun(graphics, fur, cell, 6, 13, 19);
                DrawRun(graphics, fur, cell, 7, 14, 19);
                DrawRun(graphics, fur, cell, 8, 15, 18);
                DrawPixel(graphics, highlight, cell, 14, 4);
                DrawPixel(graphics, highlight, cell, 15, 4);

                DrawPixel(graphics, collar, cell, 13, 8);
                DrawPixel(graphics, collar, cell, 14, 8);
                DrawPixel(graphics, collar, cell, 15, 8);
                if (accessory == "Bow")
                {
                    DrawPixel(graphics, collar, cell, 13, 7);
                    DrawPixel(graphics, collar, cell, 14, 6);
                    DrawPixel(graphics, collar, cell, 15, 7);
                }
                else if (accessory == "Bell")
                    DrawPixel(graphics, collar, cell, 14, 9);
                else if (accessory == "Flower")
                {
                    DrawPixel(graphics, collar, cell, 14, 2);
                    DrawPixel(graphics, collar, cell, 15, 1);
                    DrawPixel(graphics, collar, cell, 16, 2);
                }

                DrawPixel(graphics, iris, cell, 17, 5);
                graphics.FillRectangle(eye, 17.45f * cell, 5.15f * cell, 0.22f * cell, 0.72f * cell);
                graphics.FillRectangle(eyeShine, 17.18f * cell, 5.18f * cell, 0.2f * cell, 0.2f * cell);
                DrawPixel(graphics, muzzle, cell, 19, 7);
                DrawPixel(graphics, muzzle, cell, 20, 7);
                DrawPixel(graphics, muzzle, cell, 19, 8);
                DrawPixel(graphics, nose, cell, 21, 7);
                DrawPixel(graphics, whiskers, cell, 21, 6);
                DrawPixel(graphics, whiskers, cell, 22, 6);
                DrawPixel(graphics, whiskers, cell, 22, 8);
                DrawPixel(graphics, whiskers, cell, 23, 8);
                DrawPixel(graphics, eye, cell, 20, 8);
                if (meowing)
                {
                    DrawPixel(graphics, eye, cell, 21, 8);
                    DrawPixel(graphics, nose, cell, 21, 9);
                }

                if (licking)
                {
                    int pawLift = Math.Sin(animationPhase * 2.4f) > 0 ? 0 : 1;
                    DrawPixel(graphics, shade, cell, 14, 10);
                    DrawPixel(graphics, fur, cell, 15, 9 - pawLift);
                    DrawPixel(graphics, fur, cell, 16, 8 - pawLift);
                    DrawPixel(graphics, fur, cell, 17, 7 - pawLift);
                    DrawPixel(graphics, highlight, cell, 18, 7 - pawLift);
                    if (Math.Sin(animationPhase * 3.2f) > 0.1)
                    {
                        DrawPixel(graphics, nose, cell, 20, 8 - pawLift);
                        DrawPixel(graphics, nose, cell, 19, 8 - pawLift);
                    }
                }

                graphics.Restore(state);
            }
        }

        private static void DrawPixel(Graphics graphics, Brush brush, float cell, int x, int y)
        {
            graphics.FillRectangle(brush, x * cell, y * cell, cell + 0.25f, cell + 0.25f);
        }

        private static void DrawRun(Graphics graphics, Brush brush, float cell, int y, int firstX, int lastX)
        {
            graphics.FillRectangle(brush, firstX * cell, y * cell,
                (lastX - firstX + 1) * cell + 0.25f, cell + 0.25f);
        }

        private void DrawVectorCat(Graphics graphics, bool meowing)
        {
            float s = catSize;
            bool sitting = motion == CatMotion.Sitting || motion == CatMotion.Licking;
            bool licking = motion == CatMotion.Licking;
            bool running = motion == CatMotion.Running;
            float bounce = sitting ? 0 : (float)Math.Abs(Math.Sin(animationPhase * (running ? 2 : 1))) * s * (running ? 0.045f : 0.018f);
            float tailSway = (float)Math.Sin(animationPhase * (sitting ? 1.1f : running ? 2.2f : 1.5f)) *
                s * (sitting ? 0.12f : running ? 0.07f : 0.09f);
            float stride = sitting ? 0 : (float)Math.Sin(animationPhase) * (running ? 0.14f : 0.07f);
            Color shadedFur = Color.FromArgb(
                Math.Max(0, furColor.R - 45),
                Math.Max(0, furColor.G - 45),
                Math.Max(0, furColor.B - 45));
            Color lightFur = Color.FromArgb(
                Math.Min(255, furColor.R + 28),
                Math.Min(255, furColor.G + 28),
                Math.Min(255, furColor.B + 28));
            using (SolidBrush fur = new SolidBrush(furColor))
            using (SolidBrush shade = new SolidBrush(shadedFur))
            using (SolidBrush highlight = new SolidBrush(lightFur))
            using (SolidBrush innerEar = new SolidBrush(Color.FromArgb(235, 191, 199)))
            using (SolidBrush muzzle = new SolidBrush(Color.FromArgb(247, 225, 210)))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(51, 45, 59)))
            using (SolidBrush iris = new SolidBrush(Color.FromArgb(160, 177, 91)))
            using (SolidBrush eyeShine = new SolidBrush(Color.White))
            using (SolidBrush nose = new SolidBrush(Color.FromArgb(227, 133, 151)))
            using (SolidBrush collar = new SolidBrush(collarColor))
            using (Pen tail = new Pen(furColor, s * 0.09f))
            using (Pen outline = new Pen(shadedFur, Math.Max(1f, s * 0.018f)))
            using (Pen stripes = new Pen(shadedFur, Math.Max(1f, s * 0.025f)))
            using (Pen whiskers = new Pen(Color.FromArgb(135, 117, 128), Math.Max(1f, s * 0.018f)))
            {
                tail.StartCap = LineCap.Round;
                tail.EndCap = LineCap.Round;
                graphics.TranslateTransform(0, bounce);
                using (GraphicsPath tailPath = new GraphicsPath())
                {
                    float tailTip = sitting ? -0.34f * s + tailSway : -0.27f * s + tailSway;
                    tailPath.AddBezier(new PointF(-0.45f * s, 0.02f * s),
                        new PointF(-0.62f * s, 0.02f * s),
                        new PointF(-0.61f * s, tailTip - 0.08f * s),
                        new PointF(-0.79f * s, tailTip));
                    graphics.DrawPath(tail, tailPath);
                }

                if (sitting)
                {
                    graphics.FillEllipse(shade, -0.30f * s, 0.04f * s, 0.18f * s, 0.25f * s);
                    graphics.FillEllipse(shade, -0.04f * s, 0.05f * s, 0.14f * s, 0.23f * s);
                }
                else
                {
                    graphics.FillEllipse(shade, (-0.39f - stride) * s, 0.02f * s, 0.16f * s, 0.23f * s);
                    graphics.FillEllipse(shade, (-0.06f + stride) * s, 0.02f * s, 0.14f * s, 0.22f * s);
                }

                using (GraphicsPath body = new GraphicsPath())
                {
                    if (sitting)
                    {
                        body.AddBezier(new PointF(-0.42f * s, -0.16f * s), new PointF(-0.45f * s, -0.32f * s),
                            new PointF(-0.18f * s, -0.33f * s), new PointF(-0.04f * s, -0.20f * s));
                        body.AddBezier(new PointF(-0.04f * s, -0.20f * s), new PointF(0.09f * s, -0.08f * s),
                            new PointF(0.11f * s, 0.12f * s), new PointF(-0.02f * s, 0.21f * s));
                        body.AddBezier(new PointF(-0.02f * s, 0.21f * s), new PointF(-0.20f * s, 0.30f * s),
                            new PointF(-0.46f * s, 0.20f * s), new PointF(-0.48f * s, 0.03f * s));
                    }
                    else
                    {
                        body.AddBezier(new PointF(-0.51f * s, -0.04f * s), new PointF(-0.49f * s, -0.22f * s),
                            new PointF(-0.20f * s, -0.22f * s), new PointF(-0.08f * s, -0.15f * s));
                        body.AddBezier(new PointF(-0.08f * s, -0.15f * s), new PointF(0.02f * s, -0.22f * s),
                            new PointF(0.14f * s, -0.12f * s), new PointF(0.15f * s, -0.02f * s));
                        body.AddBezier(new PointF(0.15f * s, -0.02f * s), new PointF(0.16f * s, 0.13f * s),
                            new PointF(-0.18f * s, 0.21f * s), new PointF(-0.45f * s, 0.13f * s));
                    }
                    body.CloseFigure();
                    graphics.FillPath(fur, body);
                    graphics.DrawPath(outline, body);
                }

                if (!sitting)
                {
                    graphics.DrawBezier(stripes, new PointF(-0.35f * s, -0.14f * s),
                        new PointF(-0.32f * s, -0.08f * s), new PointF(-0.31f * s, 0.01f * s),
                        new PointF(-0.33f * s, 0.10f * s));
                    graphics.DrawBezier(stripes, new PointF(-0.24f * s, -0.16f * s),
                        new PointF(-0.21f * s, -0.06f * s), new PointF(-0.22f * s, 0.03f * s),
                        new PointF(-0.24f * s, 0.14f * s));
                }
                if (sitting)
                {
                    graphics.FillEllipse(fur, -0.29f * s, 0.02f * s, 0.20f * s, 0.26f * s);
                    graphics.FillEllipse(fur, -0.03f * s, 0.04f * s, 0.15f * s, 0.23f * s);
                    graphics.FillEllipse(fur, -0.24f * s, 0.19f * s, 0.20f * s, 0.11f * s);
                    graphics.FillEllipse(fur, -0.02f * s, 0.20f * s, 0.18f * s, 0.10f * s);
                }
                else
                {
                    float hindLeg = -0.39f + stride;
                    float frontLeg = -0.06f - stride;
                    graphics.FillEllipse(fur, hindLeg * s, 0.01f * s, 0.16f * s, 0.23f * s);
                    graphics.FillEllipse(fur, frontLeg * s, 0.01f * s, 0.14f * s, 0.23f * s);
                    graphics.FillEllipse(fur, (hindLeg - 0.02f) * s, 0.19f * s, 0.20f * s, 0.10f * s);
                    graphics.FillEllipse(fur, (frontLeg - 0.02f) * s, 0.19f * s, 0.18f * s, 0.10f * s);
                }

                PointF[] ear = new PointF[] {
                    new PointF(0.08f * s, -0.24f * s),
                    new PointF(0.13f * s, -0.49f * s),
                    new PointF(0.30f * s, -0.25f * s)
                };
                graphics.FillPolygon(fur, ear);
                graphics.DrawPolygon(outline, ear);
                graphics.FillPolygon(innerEar, new PointF[] {
                    new PointF(0.14f * s, -0.27f * s),
                    new PointF(0.15f * s, -0.40f * s),
                    new PointF(0.24f * s, -0.27f * s)
                });

                using (GraphicsPath head = new GraphicsPath())
                {
                    head.AddBezier(new PointF(0.04f * s, -0.19f * s), new PointF(0.03f * s, -0.31f * s),
                        new PointF(0.12f * s, -0.39f * s), new PointF(0.24f * s, -0.37f * s));
                    head.AddBezier(new PointF(0.24f * s, -0.37f * s), new PointF(0.34f * s, -0.36f * s),
                        new PointF(0.40f * s, -0.26f * s), new PointF(0.42f * s, -0.20f * s));
                    head.AddBezier(new PointF(0.42f * s, -0.20f * s), new PointF(0.49f * s, -0.17f * s),
                        new PointF(0.55f * s, -0.13f * s), new PointF(0.61f * s, -0.12f * s));
                    head.AddBezier(new PointF(0.61f * s, -0.12f * s), new PointF(0.60f * s, -0.06f * s),
                        new PointF(0.53f * s, -0.04f * s), new PointF(0.48f * s, -0.01f * s));
                    head.AddBezier(new PointF(0.48f * s, -0.01f * s), new PointF(0.43f * s, 0.08f * s),
                        new PointF(0.33f * s, 0.12f * s), new PointF(0.23f * s, 0.08f * s));
                    head.AddBezier(new PointF(0.23f * s, 0.08f * s), new PointF(0.12f * s, 0.04f * s),
                        new PointF(0.05f * s, -0.04f * s), new PointF(0.04f * s, -0.19f * s));
                    head.CloseFigure();
                    graphics.FillPath(fur, head);
                    graphics.DrawPath(outline, head);
                }
                graphics.FillEllipse(highlight, -0.015f * s, -0.03f * s, 0.12f * s, 0.19f * s);

                using (Pen collarBand = new Pen(collarColor, Math.Max(2f, s * 0.06f)))
                    graphics.DrawLine(collarBand, -0.01f * s, -0.15f * s, -0.01f * s, 0.15f * s);

                graphics.FillEllipse(iris, 0.33f * s, -0.265f * s, 0.075f * s, 0.10f * s);
                graphics.FillEllipse(dark, 0.36f * s, -0.255f * s, 0.02f * s, 0.085f * s);
                graphics.FillEllipse(eyeShine, 0.337f * s, -0.25f * s, 0.02f * s, 0.027f * s);
                graphics.FillEllipse(muzzle, 0.42f * s, -0.15f * s, 0.21f * s, 0.16f * s);
                graphics.FillPolygon(nose, new PointF[] {
                    new PointF(0.59f * s, -0.15f * s),
                    new PointF(0.66f * s, -0.12f * s),
                    new PointF(0.60f * s, -0.07f * s)
                });
                if (meowing)
                {
                    graphics.FillEllipse(dark, 0.57f * s, -0.085f * s, 0.07f * s, 0.09f * s);
                    graphics.FillEllipse(nose, 0.59f * s, -0.035f * s, 0.04f * s, 0.025f * s);
                }
                else
                    graphics.DrawArc(whiskers, 0.56f * s, -0.11f * s, 0.07f * s, 0.06f * s, 5, 155);
                graphics.DrawLine(whiskers, 0.54f * s, -0.14f * s, 0.70f * s, -0.23f * s);
                graphics.DrawLine(whiskers, 0.55f * s, -0.11f * s, 0.73f * s, -0.12f * s);
                graphics.DrawLine(whiskers, 0.54f * s, -0.08f * s, 0.69f * s, 0.00f * s);

                if (accessory == "Bow")
                {
                    graphics.FillEllipse(collar, -0.07f * s, -0.15f * s, 0.13f * s, 0.09f * s);
                    graphics.FillEllipse(collar, 0.015f * s, -0.17f * s, 0.13f * s, 0.09f * s);
                    graphics.FillEllipse(nose, 0.00f * s, -0.15f * s, 0.065f * s, 0.065f * s);
                }
                else if (accessory == "Bell")
                {
                    graphics.FillEllipse(collar, 0.015f * s, -0.05f * s, 0.10f * s, 0.10f * s);
                }
                else if (accessory == "Flower")
                {
                    graphics.FillEllipse(collar, 0.12f * s, -0.31f * s, 0.10f * s, 0.10f * s);
                    graphics.FillEllipse(collar, 0.18f * s, -0.25f * s, 0.10f * s, 0.10f * s);
                    graphics.FillEllipse(nose, 0.17f * s, -0.27f * s, 0.06f * s, 0.06f * s);
                }

                if (licking)
                {
                    float pawLift = (float)Math.Sin(animationPhase * 2.4f) * 0.025f * s;
                    using (Pen groomingPaw = new Pen(furColor, s * 0.09f))
                    using (Pen tongue = new Pen(Color.FromArgb(224, 116, 145), Math.Max(2f, s * 0.035f)))
                    {
                        groomingPaw.StartCap = LineCap.Round;
                        groomingPaw.EndCap = LineCap.Round;
                        tongue.StartCap = LineCap.Round;
                        tongue.EndCap = LineCap.Round;
                        graphics.DrawBezier(groomingPaw, new PointF(0.00f * s, 0.12f * s),
                            new PointF(0.12f * s, 0.08f * s),
                            new PointF(0.19f * s, -0.13f * s + pawLift),
                            new PointF(0.35f * s, -0.17f * s + pawLift));
                        graphics.FillEllipse(fur, 0.30f * s, -0.22f * s + pawLift, 0.12f * s, 0.10f * s);
                        if (Math.Sin(animationPhase * 3.2f) > 0.1)
                            graphics.DrawLine(tongue, 0.53f * s, -0.07f * s,
                                0.41f * s, -0.14f * s + pawLift);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                meowPlayer.Dispose();
                meowWave.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class CharacterFollowerOverlay : Form
    {
        private enum CharacterMotion
        {
            Sitting,
            Walking,
            Running
        }

        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private readonly Timer timer;
        private int buddySize;
        private int followSpeed;
        private string shotgunMode;
        private float characterX;
        private float characterY;
        private Point mousePosition;
        private DateTime lastFrame;
        private DateTime lastPointerMovement;
        private DateTime firingUntil;
        private float animationPhase;
        private int lastMoveDirection = 1;
        private CharacterMotion motion = CharacterMotion.Sitting;

        public CharacterFollowerOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Magenta;
            TransparencyKey = Color.Magenta;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);

            timer = new Timer();
            timer.Interval = 16;
            timer.Tick += FollowCursor;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
                return parameters;
            }
        }

        public void SetSettings(CatSettings settings)
        {
            buddySize = settings.Size;
            followSpeed = settings.FollowSpeed;
            shotgunMode = settings.ShotgunMode;
            if (settings.CharacterBuddyEnabled)
                StartFollowing();
            else
                StopFollowing();
        }

        public void Fire()
        {
            if (Visible && shotgunMode == "Carried by character")
            {
                firingUntil = DateTime.UtcNow.AddMilliseconds(140);
                Invalidate();
            }
        }

        private void StartFollowing()
        {
            mousePosition = Cursor.Position;
            characterX = mousePosition.X - buddySize * 0.9f;
            characterY = mousePosition.Y + buddySize * 0.36f;
            UpdateSpriteBounds();
            lastFrame = DateTime.UtcNow;
            lastPointerMovement = lastFrame;
            animationPhase = 0;
            motion = CharacterMotion.Sitting;
            if (!Visible)
                Show();
            timer.Start();
            Invalidate();
        }

        private void StopFollowing()
        {
            timer.Stop();
            if (Visible)
                Hide();
        }

        private void FollowCursor(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double elapsed = Math.Max(0.001, Math.Min(0.1, (now - lastFrame).TotalSeconds));
            lastFrame = now;
            Point previousMouse = mousePosition;
            mousePosition = Cursor.Position;
            int mouseDx = mousePosition.X - previousMouse.X;
            int mouseDy = mousePosition.Y - previousMouse.Y;
            if (mouseDx * mouseDx + mouseDy * mouseDy > 4)
            {
                lastPointerMovement = now;
                if (mouseDx != 0)
                    lastMoveDirection = mouseDx < 0 ? -1 : 1;
            }

            float targetX = mousePosition.X - buddySize * 0.9f;
            float targetY = mousePosition.Y + buddySize * 0.36f;
            float previousX = characterX;
            float previousY = characterY;
            float smoothing = 0.07f + followSpeed * 0.035f;
            characterX += (targetX - characterX) * smoothing;
            characterY += (targetY - characterY) * smoothing;
            UpdateSpriteBounds();
            float dx = characterX - previousX;
            float dy = characterY - previousY;
            float speed = (float)(Math.Sqrt(dx * dx + dy * dy) / elapsed);
            TimeSpan idleFor = now - lastPointerMovement;
            motion = speed > 120
                ? CharacterMotion.Running
                : speed > 16 || idleFor < TimeSpan.FromSeconds(1.1)
                    ? CharacterMotion.Walking
                    : CharacterMotion.Sitting;

            animationPhase += (float)(elapsed *
                (motion == CharacterMotion.Running ? 17 : motion == CharacterMotion.Walking ? 9 : 2));
            Invalidate();
        }

        private int GetCurrentFrame()
        {
            if (shotgunMode == "Carried by character")
            {
                if (DateTime.UtcNow < firingUntil)
                    return 0;
                if (motion == CharacterMotion.Running)
                    return 1;
                if (motion == CharacterMotion.Walking)
                    return ((int)Math.Floor(animationPhase / Math.PI) % 2 == 0) ? 0 : 1;

                double carryIdleSeconds = (DateTime.UtcNow - lastPointerMovement).TotalSeconds;
                return carryIdleSeconds >= 3 && ((int)((carryIdleSeconds - 3) / 3) % 2 == 1) ? 1 : 0;
            }

            if (motion == CharacterMotion.Running)
                return lastMoveDirection < 0 ? 4 : 3;
            if (motion == CharacterMotion.Walking)
                return ((int)Math.Floor(animationPhase / Math.PI) % 2 == 0) ? 1 : 2;

            double idleSeconds = (DateTime.UtcNow - lastPointerMovement).TotalSeconds;
            if (idleSeconds < 3)
                return 0;
            switch ((int)((idleSeconds - 3) / 3) % 4)
            {
                case 0:
                    return 5;
                case 1:
                    return 0;
                case 2:
                    return 6;
                default:
                    return 7;
            }
        }

        private void UpdateSpriteBounds()
        {
            int width = buddySize * 2;
            int height = width;
            Bounds = new Rectangle(
                (int)(characterX - width / 2f),
                (int)(characterY - height / 2f),
                width, height);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Magenta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            GraphicsState state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.None;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.TranslateTransform(characterX - Left, characterY - Top);
            if (Cursor.Position.X < characterX)
                e.Graphics.ScaleTransform(-1f, 1f);

            int drawSize = (int)Math.Round(buddySize * 1.45f);
            int frame = GetCurrentFrame();
            float bounce = motion == CharacterMotion.Running
                ? (float)Math.Abs(Math.Sin(animationPhase * 2)) * buddySize * 0.035f
                : motion == CharacterMotion.Walking
                    ? (float)Math.Sin(animationPhase * 2) * buddySize * 0.012f
                    : frame == 5 ? (float)Math.Sin(animationPhase * 2) * buddySize * 0.015f : 0;
            e.Graphics.TranslateTransform(0, bounce);
            Rectangle destination = new Rectangle(-drawSize / 2, -drawSize / 2, drawSize, drawSize);
            if (shotgunMode == "Carried by character")
            {
                CharacterSprites.DrawArmedFrame(e.Graphics, frame, destination);
                if (DateTime.UtcNow < firingUntil)
                {
                    int flashSize = (int)Math.Round(buddySize * 0.55f);
                    int muzzleX = (int)Math.Round(drawSize * 0.22f);
                    int muzzleY = (int)Math.Round(-drawSize * 0.13f);
                    CharacterSprites.DrawMuzzleFlash(e.Graphics,
                        new Rectangle(muzzleX, muzzleY - flashSize / 2, flashSize, flashSize));
                }
            }
            else
                CharacterSprites.DrawFrame(e.Graphics, frame, destination);
            e.Graphics.Restore(state);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ShotgunFollowerOverlay : Form
    {
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private readonly Timer timer;
        private int buddySize;
        private int followSpeed;
        private float shotgunX;
        private float shotgunY;
        private Point mousePosition;
        private DateTime lastFrame;
        private DateTime firingUntil;
        private float animationPhase;
        private int lastMoveDirection = 1;

        public ShotgunFollowerOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.Magenta;
            TransparencyKey = Color.Magenta;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);

            timer = new Timer();
            timer.Interval = 16;
            timer.Tick += FollowCursor;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
                return parameters;
            }
        }

        public void SetSettings(CatSettings settings)
        {
            buddySize = settings.Size;
            followSpeed = settings.FollowSpeed;
            if (settings.ShotgunMode == "Shotgun alone")
                StartFollowing();
            else
                StopFollowing();
        }

        public void Fire()
        {
            if (Visible)
            {
                firingUntil = DateTime.UtcNow.AddMilliseconds(140);
                Invalidate();
            }
        }

        private void StartFollowing()
        {
            mousePosition = Cursor.Position;
            shotgunX = mousePosition.X;
            shotgunY = mousePosition.Y - buddySize * 0.8f;
            UpdateSpriteBounds();
            lastFrame = DateTime.UtcNow;
            animationPhase = 0;
            if (!Visible)
                Show();
            timer.Start();
            Invalidate();
        }

        private void StopFollowing()
        {
            timer.Stop();
            if (Visible)
                Hide();
        }

        private void FollowCursor(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double elapsed = Math.Max(0.001, Math.Min(0.1, (now - lastFrame).TotalSeconds));
            lastFrame = now;
            Point previousMouse = mousePosition;
            mousePosition = Cursor.Position;
            if (mousePosition.X != previousMouse.X)
                lastMoveDirection = mousePosition.X < previousMouse.X ? -1 : 1;

            float targetX = mousePosition.X;
            float targetY = mousePosition.Y - buddySize * 0.8f;
            float smoothing = 0.07f + followSpeed * 0.035f;
            shotgunX += (targetX - shotgunX) * smoothing;
            shotgunY += (targetY - shotgunY) * smoothing;
            animationPhase += (float)(elapsed * 2);
            UpdateSpriteBounds();
            Invalidate();
        }

        private void UpdateSpriteBounds()
        {
            int width = buddySize * 3;
            Bounds = new Rectangle(
                (int)(shotgunX - width / 2f),
                (int)(shotgunY - width / 2f),
                width, width);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Color.Magenta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            GraphicsState state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.None;
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.TranslateTransform(shotgunX - Left, shotgunY - Top);
            if (lastMoveDirection < 0)
                e.Graphics.ScaleTransform(-1f, 1f);

            int drawSize = (int)Math.Round(buddySize * 1.8f);
            float bob = (float)Math.Sin(animationPhase) * buddySize * 0.01f;
            e.Graphics.TranslateTransform(0, bob);
            CharacterSprites.DrawShotgun(e.Graphics,
                new Rectangle(-drawSize / 2, -drawSize / 2, drawSize, drawSize));
            if (DateTime.UtcNow < firingUntil)
            {
                int flashSize = (int)Math.Round(buddySize * 0.62f);
                int muzzleX = (int)Math.Round(drawSize * 0.44f);
                CharacterSprites.DrawMuzzleFlash(e.Graphics,
                    new Rectangle(muzzleX, -flashSize / 2, flashSize, flashSize));
            }
            e.Graphics.Restore(state);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class DeskCusForm : Form
    {
        private static readonly Color Ink = Color.FromArgb(29, 38, 53);
        private static readonly Color Muted = Color.FromArgb(103, 115, 133);
        private static readonly Color Accent = Color.FromArgb(79, 91, 213);
        private static readonly Color Canvas = Color.FromArgb(244, 246, 250);

        private readonly TabControl tabs;
        private readonly ComboBox themeChoice;
        private readonly ComboBox taskbarChoice;
        private readonly ComboBox soundChoice;
        private readonly CheckBox taskbarAccentEnabled;
        private readonly Panel taskbarColorPreview;
        private readonly CheckBox startupEnabled;
        private readonly CheckBox catEnabled;
        private readonly CheckBox characterBuddyEnabled;
        private readonly CheckBox catRiderEnabled;
        private readonly CheckBox catMeowEnabled;
        private readonly TrackBar catMeowVolumeChoice;
        private readonly Label catMeowVolumeValue;
        private readonly Button catFurColorButton;
        private readonly Button catCollarColorButton;
        private readonly TrackBar catSizeChoice;
        private readonly TrackBar catSpeedChoice;
        private readonly Label catSizeValue;
        private readonly Label catSpeedValue;
        private readonly ComboBox catAccessoryChoice;
        private readonly ComboBox shotgunModeChoice;
        private readonly CheckBox shotgunSoundEnabled;
        private readonly TrackBar shotgunSoundVolumeChoice;
        private readonly Label shotgunSoundVolumeValue;
        private readonly Label wallpaperLabel;
        private readonly CheckBox desktopIcons;
        private readonly TextBox profileName;
        private readonly ComboBox profileChoice;
        private readonly Label status;
        private readonly string profileFile;
        private readonly string catSettingsFile;
        private List<CustomizationProfile> profiles;
        private CatSettings catSettings;
        private CatFollowerOverlay catOverlay;
        private CharacterFollowerOverlay characterOverlay;
        private ShotgunFollowerOverlay shotgunOverlay;
        private readonly ShotgunSoundPlayer shotgunSoundPlayer;
        private readonly MouseClickListener mouseClickListener;
        private bool shotgunSoundErrorShown;

        public DeskCusForm()
        {
            Text = "DeskCus - Windows customization";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(900, 690);
            Size = new Size(1040, 800);
            BackColor = Canvas;
            Font = new Font("Segoe UI", 10F);

            profileFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DeskCus", "profiles.xml");
            catSettingsFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DeskCus", "cat.xml");
            catSettings = LoadCatSettings();

            Panel header = new BrandHeader();
            header.Dock = DockStyle.Top;
            header.Height = 102;

            status = new Label();
            status.Dock = DockStyle.Bottom;
            status.Height = 38;
            status.Padding = new Padding(20, 10, 0, 0);
            status.ForeColor = Muted;
            status.BackColor = Color.White;
            status.Text = "  Ready  |  Changes apply to your account; no administrator access required.";
            status.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(229, 233, 241)))
                    e.Graphics.DrawLine(pen, 0, 0, status.Width, 0);
            };

            tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Padding = new Point(18, 9);
            tabs.Font = new Font("Segoe UI", 10F);
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(100, 42);
            tabs.DrawItem += DrawTab;
            Controls.Add(tabs);
            Controls.Add(status);
            Controls.Add(header);

            TabPage overview = CreatePage("Overview");
            TabPage appearance = CreatePage("Appearance");
            TabPage taskbar = CreatePage("Taskbar");
            TabPage desktop = CreatePage("Desktop");
            TabPage sounds = CreatePage("Sounds");
            TabPage profilesPage = CreatePage("Profiles");
            TabPage catPage = CreatePage("Cat buddy");
            TabPage buddiesPage = CreatePage("Buddies");
            TabPage startupPage = CreatePage("Startup");

            Label welcome = Heading("Make Windows feel like yours.");
            Label overviewCopy = Copy("Personalize everyday settings, save the combination you like, and come back to it whenever you want.");
            AddBlock(overview, welcome, 28, 30, 700, 42);
            AddBlock(overview, overviewCopy, 30, 82, 760, 52);
            AddBlock(overview, Card("PERSONALIZE", "Choose a light or dark app theme and set your desktop wallpaper.", 270), 28, 166, 285, 154);
            AddBlock(overview, Card("TASKBAR", "Set icon alignment and choose an accent color for the taskbar and Start menu.", 270), 333, 166, 285, 154);
            AddBlock(overview, Card("DESKTOP, SOUNDS & BUDDIES", "Manage desktop icons and sounds, or add cursor-following companions.", 270), 638, 166, 285, 154);
            AddBlock(overview, Heading("Windows settings"), 28, 354, 500, 35);
            AddBlock(overview, ActionButton("Open Personalization settings", delegate { OpenTarget("ms-settings:personalization"); }), 28, 405, 275, 48);
            AddBlock(overview, ActionButton("Open Taskbar settings", delegate { OpenTarget("ms-settings:taskbar"); }), 319, 405, 250, 48);
            AddBlock(overview, ActionButton("Open Sound settings", delegate { OpenTarget("ms-settings:sound"); }), 585, 405, 225, 48);
            AddBlock(overview, Copy("Use the tabs above for settings DeskCus can apply directly. Windows Settings remains available for more options."), 30, 480, 780, 52);

            themeChoice = Choice("Light", "Dark");
            AddBlock(appearance, Heading("Appearance"), 28, 28, 500, 42);
            AddBlock(appearance, Copy("Set the Windows app and system theme for your account."), 30, 78, 650, 32);
            AddBlock(appearance, FieldLabel("Color theme"), 30, 142, 200, 28);
            AddBlock(appearance, themeChoice, 30, 174, 280, 42);
            AddBlock(appearance, ActionButton("Apply theme", delegate { ApplyTheme(); }), 30, 236, 190, 46);
            AddBlock(appearance, Heading("Desktop wallpaper"), 28, 326, 500, 42);
            wallpaperLabel = Copy("Current wallpaper: loading...");
            AddBlock(appearance, wallpaperLabel, 30, 380, 800, 48);
            AddBlock(appearance, ActionButton("Choose wallpaper", delegate { ChooseWallpaper(); }), 30, 446, 220, 46);
            AddBlock(appearance, Copy("Supported image formats are provided by Windows. Wallpaper selection applies immediately."), 30, 510, 760, 48);

            taskbarChoice = Choice("Left", "Centered");
            AddBlock(taskbar, Heading("Taskbar alignment"), 28, 28, 500, 42);
            AddBlock(taskbar, Copy("Choose where taskbar icons sit. This preference is supported on Windows 11."), 30, 78, 760, 40);
            AddBlock(taskbar, FieldLabel("Icon alignment"), 30, 146, 200, 28);
            AddBlock(taskbar, taskbarChoice, 30, 178, 280, 42);
            AddBlock(taskbar, ActionButton("Apply alignment", delegate { ApplyTaskbarAlignment(); }), 30, 240, 205, 46);
            AddBlock(taskbar, ActionButton("Open Taskbar settings", delegate { OpenTarget("ms-settings:taskbar"); }), 251, 240, 235, 46);
            AddBlock(taskbar, Copy("Windows may require signing out or restarting Explorer before alignment changes appear. DeskCus does not restart it automatically."), 30, 304, 760, 58);

            AddBlock(taskbar, Heading("Taskbar color"), 28, 384, 500, 42);
            AddBlock(taskbar, Copy("Choose an accent color for the taskbar and Start menu. Windows 11 may require dark mode."), 30, 432, 760, 42);
            taskbarAccentEnabled = new CheckBox();
            taskbarAccentEnabled.Text = "Show accent color on Start and taskbar";
            taskbarAccentEnabled.AutoSize = true;
            taskbarAccentEnabled.Font = new Font("Segoe UI Semibold", 10F);
            taskbarAccentEnabled.ForeColor = Ink;
            AddBlock(taskbar, taskbarAccentEnabled, 30, 486, 390, 34);
            taskbarColorPreview = new Panel();
            taskbarColorPreview.BorderStyle = BorderStyle.FixedSingle;
            AddBlock(taskbar, taskbarColorPreview, 30, 536, 48, 40);
            AddBlock(taskbar, ActionButton("Choose accent color", delegate { ChooseTaskbarColor(); }), 92, 534, 210, 44);
            AddBlock(taskbar, ActionButton("Apply taskbar color", delegate { ApplyTaskbarColor(); }), 30, 596, 210, 44);
            AddBlock(taskbar, Copy("Color availability and appearance depend on your Windows version and theme settings."), 30, 652, 760, 44);

            desktopIcons = new CheckBox();
            desktopIcons.Text = "Show desktop icons";
            desktopIcons.AutoSize = true;
            desktopIcons.Font = new Font("Segoe UI Semibold", 11F);
            desktopIcons.ForeColor = Ink;
            AddBlock(desktop, Heading("Desktop icons"), 28, 28, 500, 42);
            AddBlock(desktop, Copy("Show or hide desktop icons for your Windows account. Your files are not changed or deleted."), 30, 78, 760, 48);
            AddBlock(desktop, desktopIcons, 30, 154, 300, 34);
            AddBlock(desktop, ActionButton("Apply desktop setting", delegate { ApplyDesktopIcons(); }), 30, 210, 230, 46);
            AddBlock(desktop, ActionButton("Open Personalization settings", delegate { OpenTarget("ms-settings:themes"); }), 30, 282, 275, 46);

            soundChoice = Choice("Default sounds", "No sounds");
            AddBlock(sounds, Heading("System sounds"), 28, 28, 500, 42);
            AddBlock(sounds, Copy("Use the default Windows sound scheme or silence system event sounds for your account."), 30, 78, 760, 48);
            AddBlock(sounds, FieldLabel("Sound scheme"), 30, 150, 200, 28);
            AddBlock(sounds, soundChoice, 30, 182, 280, 42);
            AddBlock(sounds, ActionButton("Apply sound scheme", delegate { ApplySoundScheme(); }), 30, 246, 230, 46);
            AddBlock(sounds, ActionButton("Open classic Sound settings", delegate { OpenTarget("control.exe", "mmsys.cpl,,2"); }), 30, 318, 285, 46);

            profileName = new TextBox();
            profileName.Font = new Font("Segoe UI", 10F);
            profileName.BorderStyle = BorderStyle.FixedSingle;
            profileChoice = new ComboBox();
            profileChoice.DropDownStyle = ComboBoxStyle.DropDownList;
            profileChoice.Font = new Font("Segoe UI", 10F);
            profileChoice.Width = 300;
            AddBlock(profilesPage, Heading("Customization profiles"), 28, 28, 550, 42);
            AddBlock(profilesPage, Copy("Save your theme, wallpaper, taskbar alignment and color, desktop icons, sounds, and companion settings."), 30, 78, 780, 48);
            AddBlock(profilesPage, FieldLabel("Profile name"), 30, 148, 200, 26);
            AddBlock(profilesPage, profileName, 30, 178, 360, 36);
            AddBlock(profilesPage, ActionButton("Save current settings", delegate { SaveProfile(); }), 30, 230, 235, 46);
            AddBlock(profilesPage, FieldLabel("Saved profiles"), 30, 318, 200, 26);
            AddBlock(profilesPage, profileChoice, 30, 348, 360, 38);
            AddBlock(profilesPage, ActionButton("Apply profile", delegate { ApplyProfile(); }), 30, 408, 185, 46);
            AddBlock(profilesPage, ActionButton("Delete profile", delegate { DeleteProfile(); }), 229, 408, 180, 46);
            AddBlock(profilesPage, Copy("Profiles are stored locally in your Windows account under AppData\\Roaming\\DeskCus."), 30, 480, 760, 48);

            AddBlock(catPage, Heading("A little desktop companion"), 28, 28, 600, 42);
            AddBlock(catPage, Copy("Your supplied pixel cat walks or runs after the pointer, sits at rest, and lifts a paw to groom after 3 seconds. Customize its color, size, speed, and accessory."), 30, 78, 790, 48);
            catEnabled = new CheckBox();
            catEnabled.Text = "Enable the cat follower";
            catEnabled.Checked = catSettings.Enabled;
            catEnabled.AutoSize = true;
            catEnabled.Font = new Font("Segoe UI Semibold", 10F);
            catEnabled.ForeColor = Ink;
            AddBlock(catPage, catEnabled, 30, 140, 320, 34);

            catFurColorButton = ColorButton("Fur color", ColorValues.ParseHex(catSettings.FurColor));
            catFurColorButton.Click += delegate { ChooseCatColor(catFurColorButton); };
            catCollarColorButton = ColorButton("Accessory color", ColorValues.ParseHex(catSettings.CollarColor));
            catCollarColorButton.Click += delegate { ChooseCatColor(catCollarColorButton); };
            AddBlock(catPage, catFurColorButton, 30, 202, 205, 44);
            AddBlock(catPage, catCollarColorButton, 251, 202, 205, 44);

            AddBlock(catPage, FieldLabel("Cat size"), 30, 276, 180, 28);
            catSizeValue = Copy(catSettings.Size + " px");
            AddBlock(catPage, catSizeValue, 426, 276, 100, 28);
            catSizeChoice = new TrackBar();
            catSizeChoice.Minimum = 40;
            catSizeChoice.Maximum = 112;
            catSizeChoice.TickFrequency = 12;
            catSizeChoice.Value = catSettings.Size;
            catSizeChoice.SmallChange = 4;
            catSizeChoice.LargeChange = 8;
            catSizeChoice.ValueChanged += delegate { catSizeValue.Text = catSizeChoice.Value + " px"; };
            AddBlock(catPage, catSizeChoice, 28, 302, 400, 48);

            AddBlock(catPage, FieldLabel("Follow speed"), 30, 366, 180, 28);
            catSpeedValue = Copy(catSettings.FollowSpeed + " / 10");
            AddBlock(catPage, catSpeedValue, 426, 366, 100, 28);
            catSpeedChoice = new TrackBar();
            catSpeedChoice.Minimum = 1;
            catSpeedChoice.Maximum = 10;
            catSpeedChoice.TickFrequency = 1;
            catSpeedChoice.Value = catSettings.FollowSpeed;
            catSpeedChoice.ValueChanged += delegate { catSpeedValue.Text = catSpeedChoice.Value + " / 10"; };
            AddBlock(catPage, catSpeedChoice, 28, 392, 400, 48);

            AddBlock(catPage, FieldLabel("Accessory"), 30, 456, 180, 28);
            catAccessoryChoice = Choice("None", "Bow");
            catAccessoryChoice.Items.Add("Bell");
            catAccessoryChoice.Items.Add("Flower");
            catAccessoryChoice.SelectedItem = catSettings.Accessory;
            AddBlock(catPage, catAccessoryChoice, 30, 486, 250, 40);
            catMeowEnabled = new CheckBox();
            catMeowEnabled.Text = "Enable occasional synthesized meows";
            catMeowEnabled.Checked = catSettings.MeowEnabled;
            catMeowEnabled.AutoSize = true;
            catMeowEnabled.ForeColor = Ink;
            AddBlock(catPage, catMeowEnabled, 30, 540, 360, 32);
            AddBlock(catPage, FieldLabel("Meow volume"), 430, 536, 180, 28);
            catMeowVolumeValue = Copy(catSettings.MeowVolume + "%");
            AddBlock(catPage, catMeowVolumeValue, 750, 536, 70, 28);
            catMeowVolumeChoice = new TrackBar();
            catMeowVolumeChoice.Minimum = 0;
            catMeowVolumeChoice.Maximum = 100;
            catMeowVolumeChoice.TickFrequency = 10;
            catMeowVolumeChoice.SmallChange = 5;
            catMeowVolumeChoice.LargeChange = 10;
            catMeowVolumeChoice.Value = catSettings.MeowVolume;
            catMeowVolumeChoice.ValueChanged += delegate
            {
                catMeowVolumeValue.Text = catMeowVolumeChoice.Value + "%";
            };
            AddBlock(catPage, catMeowVolumeChoice, 425, 558, 395, 44);
            AddBlock(catPage, ActionButton("Apply cat settings", delegate { ApplyCatSettingsFromUi(); }), 30, 588, 220, 46);
            AddBlock(catPage, Copy("Adjust meow volume with the slider, then apply. Close DeskCus to dismiss the cat."), 30, 650, 780, 48);

            AddBlock(buddiesPage, Heading("Your character companions"), 28, 28, 600, 42);
            AddBlock(buddiesPage, Copy("The unarmed character uses all eight poses from your sprite sheet. Carry mode switches to two non-firing poses."), 30, 78, 790, 48);
            characterBuddyEnabled = new CheckBox();
            characterBuddyEnabled.Text = "Enable the character buddy";
            characterBuddyEnabled.Checked = catSettings.CharacterBuddyEnabled;
            characterBuddyEnabled.AutoSize = true;
            characterBuddyEnabled.Font = new Font("Segoe UI Semibold", 10F);
            characterBuddyEnabled.ForeColor = Ink;
            AddBlock(buddiesPage, characterBuddyEnabled, 30, 150, 360, 34);

            catRiderEnabled = new CheckBox();
            catRiderEnabled.Text = "Have the character ride on the cat";
            catRiderEnabled.Checked = catSettings.CatRiderEnabled;
            catRiderEnabled.AutoSize = true;
            catRiderEnabled.Font = new Font("Segoe UI Semibold", 10F);
            catRiderEnabled.ForeColor = Ink;
            AddBlock(buddiesPage, catRiderEnabled, 30, 208, 400, 34);
            AddBlock(buddiesPage, Copy("The rider appears whenever the cat follower is enabled. Both companion options can be used at the same time."), 30, 254, 790, 48);
            AddBlock(buddiesPage, FieldLabel("Shotgun mode"), 30, 326, 240, 28);
            shotgunModeChoice = Choice("Off", "Carried by character");
            shotgunModeChoice.Items.Add("Shotgun alone");
            shotgunModeChoice.SelectedItem = catSettings.ShotgunMode;
            AddBlock(buddiesPage, shotgunModeChoice, 30, 356, 300, 40);
            AddBlock(buddiesPage, Copy("Left-click for a brief muzzle flash (visual only; no bullets or hit effects). Carry mode uses the character buddy or enabled cat rider; alone mode follows the pointer."), 30, 410, 790, 48);
            shotgunSoundEnabled = new CheckBox();
            shotgunSoundEnabled.Text = "Play the supplied shotgun sound";
            shotgunSoundEnabled.Checked = catSettings.ShotgunSoundEnabled;
            shotgunSoundEnabled.AutoSize = true;
            shotgunSoundEnabled.Font = new Font("Segoe UI Semibold", 10F);
            shotgunSoundEnabled.ForeColor = Ink;
            AddBlock(buddiesPage, shotgunSoundEnabled, 30, 470, 370, 34);
            AddBlock(buddiesPage, FieldLabel("Shotgun volume"), 30, 516, 200, 28);
            shotgunSoundVolumeValue = Copy(catSettings.ShotgunSoundVolume + "%");
            AddBlock(buddiesPage, shotgunSoundVolumeValue, 250, 516, 70, 28);
            shotgunSoundVolumeChoice = new TrackBar();
            shotgunSoundVolumeChoice.Minimum = 0;
            shotgunSoundVolumeChoice.Maximum = 100;
            shotgunSoundVolumeChoice.TickFrequency = 10;
            shotgunSoundVolumeChoice.SmallChange = 5;
            shotgunSoundVolumeChoice.LargeChange = 10;
            shotgunSoundVolumeChoice.Value = catSettings.ShotgunSoundVolume;
            shotgunSoundVolumeChoice.ValueChanged += delegate
            {
                shotgunSoundVolumeValue.Text = shotgunSoundVolumeChoice.Value + "%";
            };
            AddBlock(buddiesPage, shotgunSoundVolumeChoice, 28, 540, 400, 48);
            AddBlock(buddiesPage, ActionButton("Apply buddy settings", delegate { ApplyCatSettingsFromUi(); }), 30, 606, 230, 46);

            AddBlock(startupPage, Heading("Start with Windows"), 28, 28, 600, 42);
            AddBlock(startupPage, Copy("Choose whether DeskCus opens automatically when you sign in to this Windows account."), 30, 78, 790, 48);
            startupEnabled = new CheckBox();
            startupEnabled.Text = "Launch DeskCus when I sign in to Windows";
            startupEnabled.Checked = WindowsSettings.GetLaunchAtSignIn();
            startupEnabled.AutoSize = true;
            startupEnabled.Font = new Font("Segoe UI Semibold", 10F);
            startupEnabled.ForeColor = Ink;
            AddBlock(startupPage, startupEnabled, 30, 150, 400, 36);
            AddBlock(startupPage, ActionButton("Apply startup setting", delegate { ApplyStartupSetting(); }), 30, 210, 230, 46);
            AddBlock(startupPage, Copy("This affects only your Windows account and does not require administrator access. Uncheck and apply to turn it off."), 30, 280, 790, 60);

            LoadProfiles();
            RefreshCurrentSettings();
            catOverlay = new CatFollowerOverlay();
            characterOverlay = new CharacterFollowerOverlay();
            shotgunOverlay = new ShotgunFollowerOverlay();
            shotgunSoundPlayer = new ShotgunSoundPlayer();
            mouseClickListener = new MouseClickListener();
            mouseClickListener.LeftButtonDown += HandleLeftMouseButtonDown;
            Shown += delegate
            {
                catOverlay.SetSettings(catSettings);
                characterOverlay.SetSettings(catSettings);
                shotgunOverlay.SetSettings(catSettings);
                TryConfigureShotgunSound(catSettings, false);
                UpdateShotgunClickMonitoring();
            };
            FormClosed += delegate
            {
                mouseClickListener.Dispose();
                shotgunSoundPlayer.Dispose();
                catOverlay.Dispose();
                characterOverlay.Dispose();
                shotgunOverlay.Dispose();
            };
        }

        private TabPage CreatePage(string title)
        {
            TabPage page = new TabPage(title);
            page.BackColor = Canvas;
            page.AutoScroll = true;
            tabs.TabPages.Add(page);
            return page;
        }

        private static Label Heading(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI Semibold", 17F),
                ForeColor = Ink,
                AutoSize = true
            };
        }

        private static Label Copy(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 10F),
                ForeColor = Muted,
                AutoSize = true,
                MaximumSize = new Size(800, 0)
            };
        }

        private static Label FieldLabel(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI Semibold", 10F),
                ForeColor = Ink,
                AutoSize = true
            };
        }

        private static ComboBox Choice(string first, string second)
        {
            ComboBox combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Font = new Font("Segoe UI", 10F);
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = Color.White;
            combo.ForeColor = Ink;
            combo.Items.Add(first);
            combo.Items.Add(second);
            combo.SelectedIndex = 0;
            return combo;
        }

        private static Button ActionButton(string text, EventHandler handler)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = new Font("Segoe UI Semibold", 9.5F);
            button.ForeColor = Color.White;
            button.BackColor = Accent;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(65, 77, 195);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(54, 65, 174);
            button.Size = new Size(220, 44);
            button.Cursor = Cursors.Hand;
            button.Click += handler;
            return button;
        }

        private static Button ColorButton(string text, Color color)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = new Font("Segoe UI Semibold", 9.5F);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(220, 225, 235);
            button.FlatAppearance.BorderSize = 1;
            button.Size = new Size(205, 44);
            button.Cursor = Cursors.Hand;
            SetColorButton(button, color);
            return button;
        }

        private static void SetColorButton(Button button, Color color)
        {
            button.BackColor = color;
            int brightness = (color.R * 299 + color.G * 587 + color.B * 114) / 1000;
            button.ForeColor = brightness > 150 ? Ink : Color.White;
        }

        private void ChooseCatColor(Button button)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = button.BackColor;
                dialog.FullOpen = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetColorButton(button, dialog.Color);
            }
        }

        private static Panel Card(string title, string description, int width)
        {
            Panel panel = new Panel();
            panel.BackColor = Color.White;
            panel.Size = new Size(width, 145);
            panel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen border = new Pen(Color.FromArgb(226, 231, 240)))
                    e.Graphics.DrawRectangle(border, 0, 0, panel.Width - 1, panel.Height - 1);
                using (SolidBrush marker = new SolidBrush(Accent))
                    e.Graphics.FillRectangle(marker, 0, 0, 4, panel.Height);
            };
            Label cardTitle = FieldLabel(title);
            cardTitle.Location = new Point(18, 18);
            Label cardCopy = Copy(description);
            cardCopy.Location = new Point(18, 52);
            cardCopy.MaximumSize = new Size(width - 36, 0);
            panel.Controls.Add(cardTitle);
            panel.Controls.Add(cardCopy);
            return panel;
        }

        private static void AddBlock(Control parent, Control child, int x, int y, int width, int height)
        {
            child.Location = new Point(x, y);
            child.Size = new Size(width, height);
            parent.Controls.Add(child);
        }

        private void DrawTab(object sender, DrawItemEventArgs e)
        {
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush background = new SolidBrush(selected ? Color.White : Canvas))
                e.Graphics.FillRectangle(background, e.Bounds);
            string text = tabs.TabPages[e.Index].Text;
            using (Font font = new Font("Segoe UI Semibold", 9.5F))
            using (SolidBrush foreground = new SolidBrush(selected ? Accent : Muted))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                e.Graphics.DrawString(text, font, foreground, e.Bounds, format);
            }
            if (selected)
            {
                using (Pen indicator = new Pen(Accent, 3F))
                    e.Graphics.DrawLine(indicator, e.Bounds.Left + 18, e.Bounds.Bottom - 2, e.Bounds.Right - 18, e.Bounds.Bottom - 2);
            }
        }

        private void RefreshCurrentSettings()
        {
            themeChoice.SelectedItem = WindowsSettings.GetTheme();
            taskbarChoice.SelectedIndex = WindowsSettings.GetTaskbarAlignment();
            taskbarAccentEnabled.Checked = WindowsSettings.GetTaskbarAccentEnabled();
            taskbarColorPreview.BackColor = WindowsSettings.GetTaskbarAccentColor();
            desktopIcons.Checked = WindowsSettings.GetDesktopIconsVisible();
            soundChoice.SelectedIndex = WindowsSettings.GetSoundsEnabled() ? 0 : 1;
            wallpaperLabel.Text = "Current wallpaper: " + WindowsSettings.GetWallpaper();
        }

        private void ApplyTheme()
        {
            WindowsSettings.SetTheme(Convert.ToString(themeChoice.SelectedItem));
            SetStatus("Theme applied. Some apps may need to be reopened to reflect the change.");
        }

        private void ChooseWallpaper()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose a desktop wallpaper";
                dialog.Filter = "Image files|*.bmp;*.jpg;*.jpeg;*.png;*.gif;*.tif;*.tiff|All files|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                WindowsSettings.SetWallpaper(dialog.FileName);
                wallpaperLabel.Text = "Current wallpaper: " + dialog.FileName;
                SetStatus("Wallpaper applied.");
            }
        }

        private void ApplyTaskbarAlignment()
        {
            WindowsSettings.SetTaskbarAlignment(taskbarChoice.SelectedIndex);
            SetStatus("Taskbar alignment saved. Windows may need to refresh Explorer or sign out.");
        }

        private void ChooseTaskbarColor()
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = taskbarColorPreview.BackColor;
                dialog.FullOpen = true;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                taskbarColorPreview.BackColor = dialog.Color;
            }
        }

        private void ApplyTaskbarColor()
        {
            WindowsSettings.SetTaskbarAccent(taskbarColorPreview.BackColor, taskbarAccentEnabled.Checked);
            SetStatus(taskbarAccentEnabled.Checked
                ? "Accent saved. Windows may require dark mode or an Explorer refresh to show it."
                : "Taskbar accent color is turned off. Your selected color is saved.");
        }

        private void ApplyDesktopIcons()
        {
            WindowsSettings.SetDesktopIconsVisible(desktopIcons.Checked);
            SetStatus("Desktop icon visibility updated.");
        }

        private void ApplySoundScheme()
        {
            WindowsSettings.SetSoundsEnabled(soundChoice.SelectedIndex == 0);
            SetStatus("System sound scheme updated.");
        }

        private void ApplyStartupSetting()
        {
            WindowsSettings.SetLaunchAtSignIn(startupEnabled.Checked);
            SetStatus(startupEnabled.Checked
                ? "DeskCus will launch when you sign in to Windows."
                : "DeskCus has been removed from Windows startup.");
        }

        private void ApplyCatSettingsFromUi()
        {
            CatSettings updated = new CatSettings
            {
                Enabled = catEnabled.Checked,
                FurColor = ColorValues.ToHex(catFurColorButton.BackColor),
                CollarColor = ColorValues.ToHex(catCollarColorButton.BackColor),
                Size = catSizeChoice.Value,
                FollowSpeed = catSpeedChoice.Value,
                Accessory = Convert.ToString(catAccessoryChoice.SelectedItem),
                MeowEnabled = catMeowEnabled.Checked,
                MeowVolume = catMeowVolumeChoice.Value,
                CharacterBuddyEnabled = characterBuddyEnabled.Checked,
                CatRiderEnabled = catRiderEnabled.Checked,
                ShotgunMode = Convert.ToString(shotgunModeChoice.SelectedItem),
                ShotgunSoundEnabled = shotgunSoundEnabled.Checked,
                ShotgunSoundVolume = shotgunSoundVolumeChoice.Value
            };
            ValidateCatSettings(updated);
            if (!TryConfigureShotgunSound(updated, true))
                return;
            SaveCatSettings(updated);
            catSettings = updated;
            catOverlay.SetSettings(catSettings);
            characterOverlay.SetSettings(catSettings);
            shotgunOverlay.SetSettings(catSettings);
            UpdateShotgunClickMonitoring();
            SetStatus("Cat and companion settings saved.");
        }

        private void UpdateShotgunClickMonitoring()
        {
            try
            {
                mouseClickListener.SetEnabled(catSettings.ShotgunMode != "Off");
            }
            catch (Win32Exception ex)
            {
                SetStatus("Could not activate shotgun click detection: " + ex.Message);
            }
        }

        private bool TryConfigureShotgunSound(CatSettings settings, bool showErrorDialog)
        {
            try
            {
                bool enabled = settings.ShotgunMode != "Off" && settings.ShotgunSoundEnabled;
                shotgunSoundPlayer.Configure(enabled, settings.ShotgunSoundVolume);
                shotgunSoundErrorShown = false;
                return true;
            }
            catch (FileNotFoundException ex)
            {
                if (showErrorDialog)
                    MessageBox.Show(this, ex.Message, "Shotgun sound not found",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("The shotgun sound MP3 is missing from Downloads.");
                return false;
            }
            catch (InvalidOperationException ex)
            {
                if (showErrorDialog)
                    MessageBox.Show(this, ex.Message, "Shotgun sound unavailable",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("The shotgun sound could not be configured: " + ex.Message);
                return false;
            }
            catch (Win32Exception ex)
            {
                if (showErrorDialog)
                    MessageBox.Show(this, ex.Message, "Shotgun sound unavailable",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SetStatus("The shotgun sound volume could not be set: " + ex.Message);
                return false;
            }
        }

        private void TryPlayShotgunSound()
        {
            if (!shotgunSoundPlayer.IsConfigured || shotgunSoundErrorShown)
                return;
            try
            {
                shotgunSoundPlayer.Play();
            }
            catch (InvalidOperationException ex)
            {
                shotgunSoundErrorShown = true;
                SetStatus("Shotgun sound playback failed: " + ex.Message);
            }
        }

        private void HandleLeftMouseButtonDown(object sender, EventArgs e)
        {
            catOverlay.Fire();
            characterOverlay.Fire();
            shotgunOverlay.Fire();
            TryPlayShotgunSound();
        }

        private CatSettings LoadCatSettings()
        {
            CatSettings settings = new CatSettings();
            if (!File.Exists(catSettingsFile))
                return settings;

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(CatSettings));
                using (FileStream stream = File.OpenRead(catSettingsFile))
                    settings = (CatSettings)serializer.Deserialize(stream);
                ValidateCatSettings(settings);
                return settings;
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidDataException("DeskCus could not read the saved cat settings. The settings file may be damaged.", ex);
            }
        }

        private void SaveCatSettings(CatSettings settings)
        {
            string directory = Path.GetDirectoryName(catSettingsFile);
            Directory.CreateDirectory(directory);
            XmlSerializer serializer = new XmlSerializer(typeof(CatSettings));
            using (FileStream stream = File.Create(catSettingsFile))
                serializer.Serialize(stream, settings);
        }

        private static void ValidateCatSettings(CatSettings settings)
        {
            if (settings == null || settings.Size < 40 || settings.Size > 112 ||
                settings.FollowSpeed < 1 || settings.FollowSpeed > 10 ||
                settings.MeowVolume < 0 || settings.MeowVolume > 100 ||
                settings.ShotgunSoundVolume < 0 || settings.ShotgunSoundVolume > 100 ||
                (settings.ShotgunMode != "Off" && settings.ShotgunMode != "Carried by character" &&
                 settings.ShotgunMode != "Shotgun alone") ||
                (settings.Accessory != "None" && settings.Accessory != "Bow" &&
                 settings.Accessory != "Bell" && settings.Accessory != "Flower"))
                throw new InvalidDataException("Saved cat settings contain unsupported values.");
            ColorValues.ParseHex(settings.FurColor);
            ColorValues.ParseHex(settings.CollarColor);
        }

        private void SetCatControls(CatSettings settings)
        {
            catEnabled.Checked = settings.Enabled;
            SetColorButton(catFurColorButton, ColorValues.ParseHex(settings.FurColor));
            SetColorButton(catCollarColorButton, ColorValues.ParseHex(settings.CollarColor));
            catSizeChoice.Value = settings.Size;
            catSpeedChoice.Value = settings.FollowSpeed;
            catAccessoryChoice.SelectedItem = settings.Accessory;
            catMeowEnabled.Checked = settings.MeowEnabled;
            catMeowVolumeChoice.Value = settings.MeowVolume;
            characterBuddyEnabled.Checked = settings.CharacterBuddyEnabled;
            catRiderEnabled.Checked = settings.CatRiderEnabled;
            shotgunModeChoice.SelectedItem = settings.ShotgunMode;
            shotgunSoundEnabled.Checked = settings.ShotgunSoundEnabled;
            shotgunSoundVolumeChoice.Value = settings.ShotgunSoundVolume;
            shotgunSoundVolumeValue.Text = settings.ShotgunSoundVolume + "%";
        }

        private void SaveProfile()
        {
            string name = profileName.Text.Trim();
            if (name.Length == 0)
            {
                MessageBox.Show(this, "Enter a name for this profile.", "Profile name required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            CustomizationProfile existing = FindProfile(name);
            if (existing != null && MessageBox.Show(this, "A profile with this name already exists. Replace it?", "Replace profile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            CustomizationProfile profile = CaptureProfile(name);
            if (existing == null)
                profiles.Add(profile);
            else
            {
                existing.Theme = profile.Theme;
                existing.WallpaperPath = profile.WallpaperPath;
                existing.DesktopIconsVisible = profile.DesktopIconsVisible;
                existing.TaskbarAlignment = profile.TaskbarAlignment;
                existing.SoundsEnabled = profile.SoundsEnabled;
                existing.TaskbarAccentEnabled = profile.TaskbarAccentEnabled;
                existing.TaskbarAccentColor = profile.TaskbarAccentColor;
                existing.CatEnabled = profile.CatEnabled;
                existing.CatFurColor = profile.CatFurColor;
                existing.CatCollarColor = profile.CatCollarColor;
                existing.CatSize = profile.CatSize;
                existing.CatFollowSpeed = profile.CatFollowSpeed;
                existing.CatAccessory = profile.CatAccessory;
                existing.CatMeowEnabled = profile.CatMeowEnabled;
                existing.CatMeowVolume = profile.CatMeowVolume;
                existing.CharacterBuddyEnabled = profile.CharacterBuddyEnabled;
                existing.CatRiderEnabled = profile.CatRiderEnabled;
                existing.ShotgunMode = profile.ShotgunMode;
                existing.ShotgunSoundEnabled = profile.ShotgunSoundEnabled;
                existing.ShotgunSoundVolume = profile.ShotgunSoundVolume;
            }

            SaveProfilesToDisk();
            RefreshProfileChoices(name);
            SetStatus("Profile saved on this PC.");
        }

        private void ApplyProfile()
        {
            CustomizationProfile profile = SelectedProfile();
            if (profile == null)
            {
                MessageBox.Show(this, "Choose a saved profile first.", "No profile selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ValidateProfile(profile);
            bool wallpaperSkipped = !String.IsNullOrEmpty(profile.WallpaperPath) && !File.Exists(profile.WallpaperPath);
            CatSettings profileCat = ProfileCatSettings(profile);
            if (profileCat != null && !TryConfigureShotgunSound(profileCat, true))
                return;
            WindowsSettings.SetTheme(profile.Theme);
            WindowsSettings.SetTaskbarAlignment(profile.TaskbarAlignment);
            WindowsSettings.SetDesktopIconsVisible(profile.DesktopIconsVisible);
            WindowsSettings.SetSoundsEnabled(profile.SoundsEnabled);
            if (profile.TaskbarAccentEnabled.HasValue)
                WindowsSettings.SetTaskbarAccent(ParseProfileColor(profile.TaskbarAccentColor), profile.TaskbarAccentEnabled.Value);
            if (profileCat != null)
            {
                SaveCatSettings(profileCat);
                catSettings = profileCat;
                SetCatControls(catSettings);
                catOverlay.SetSettings(catSettings);
                characterOverlay.SetSettings(catSettings);
                shotgunOverlay.SetSettings(catSettings);
                UpdateShotgunClickMonitoring();
            }
            if (!String.IsNullOrEmpty(profile.WallpaperPath) && !wallpaperSkipped)
                WindowsSettings.SetWallpaper(profile.WallpaperPath);

            RefreshCurrentSettings();
            SetStatus(wallpaperSkipped
                ? "Profile applied, but its wallpaper file is missing. Choose a new wallpaper in Appearance."
                : "Profile applied. Taskbar changes may need an Explorer refresh or sign-out.");
        }

        private void DeleteProfile()
        {
            CustomizationProfile profile = SelectedProfile();
            if (profile == null)
            {
                MessageBox.Show(this, "Choose a saved profile first.", "No profile selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "Delete the profile \"" + profile.Name + "\"?", "Delete profile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            profiles.Remove(profile);
            SaveProfilesToDisk();
            RefreshProfileChoices(null);
            SetStatus("Profile deleted.");
        }

        private CustomizationProfile CaptureProfile(string name)
        {
            Color taskbarColor = WindowsSettings.GetTaskbarAccentColor();
            return new CustomizationProfile
            {
                Name = name,
                Theme = WindowsSettings.GetTheme(),
                WallpaperPath = WindowsSettings.GetWallpaper(),
                DesktopIconsVisible = WindowsSettings.GetDesktopIconsVisible(),
                TaskbarAlignment = WindowsSettings.GetTaskbarAlignment(),
                SoundsEnabled = WindowsSettings.GetSoundsEnabled(),
                TaskbarAccentEnabled = WindowsSettings.GetTaskbarAccentEnabled(),
                TaskbarAccentColor = ColorValues.ToHex(taskbarColor),
                CatEnabled = catSettings.Enabled,
                CatFurColor = catSettings.FurColor,
                CatCollarColor = catSettings.CollarColor,
                CatSize = catSettings.Size,
                CatFollowSpeed = catSettings.FollowSpeed,
                CatAccessory = catSettings.Accessory,
                CatMeowEnabled = catSettings.MeowEnabled,
                CatMeowVolume = catSettings.MeowVolume,
                CharacterBuddyEnabled = catSettings.CharacterBuddyEnabled,
                CatRiderEnabled = catSettings.CatRiderEnabled,
                ShotgunMode = catSettings.ShotgunMode,
                ShotgunSoundEnabled = catSettings.ShotgunSoundEnabled,
                ShotgunSoundVolume = catSettings.ShotgunSoundVolume
            };
        }

        private static CatSettings ProfileCatSettings(CustomizationProfile profile)
        {
            if (!profile.CatEnabled.HasValue)
                return null;
            return new CatSettings
            {
                Enabled = profile.CatEnabled.Value,
                FurColor = profile.CatFurColor,
                CollarColor = profile.CatCollarColor,
                Size = profile.CatSize.Value,
                FollowSpeed = profile.CatFollowSpeed.Value,
                Accessory = profile.CatAccessory,
                MeowEnabled = !profile.CatMeowEnabled.HasValue || profile.CatMeowEnabled.Value,
                MeowVolume = profile.CatMeowVolume.HasValue ? profile.CatMeowVolume.Value : 30,
                CharacterBuddyEnabled = profile.CharacterBuddyEnabled.HasValue && profile.CharacterBuddyEnabled.Value,
                CatRiderEnabled = profile.CatRiderEnabled.HasValue && profile.CatRiderEnabled.Value,
                ShotgunMode = String.IsNullOrEmpty(profile.ShotgunMode) ? "Off" : profile.ShotgunMode,
                ShotgunSoundEnabled = !profile.ShotgunSoundEnabled.HasValue || profile.ShotgunSoundEnabled.Value,
                ShotgunSoundVolume = profile.ShotgunSoundVolume.HasValue
                    ? profile.ShotgunSoundVolume.Value
                    : 50
            };
        }

        private CustomizationProfile FindProfile(string name)
        {
            foreach (CustomizationProfile profile in profiles)
                if (String.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase))
                    return profile;
            return null;
        }

        private CustomizationProfile SelectedProfile()
        {
            return profileChoice.SelectedItem as CustomizationProfile;
        }

        private void ValidateProfile(CustomizationProfile profile)
        {
            if (profile == null || String.IsNullOrWhiteSpace(profile.Name) ||
                (profile.Theme != "Light" && profile.Theme != "Dark") ||
                (profile.TaskbarAlignment != 0 && profile.TaskbarAlignment != 1))
                throw new InvalidDataException("The selected profile contains invalid settings. Delete it and create a new profile.");
            if (profile.TaskbarAccentEnabled.HasValue != !String.IsNullOrEmpty(profile.TaskbarAccentColor))
                throw new InvalidDataException("The selected profile contains incomplete taskbar color settings.");
            if (profile.TaskbarAccentEnabled.HasValue)
                ParseProfileColor(profile.TaskbarAccentColor);

            bool hasCatSettings = profile.CatEnabled.HasValue || profile.CatSize.HasValue ||
                profile.CatFollowSpeed.HasValue || !String.IsNullOrEmpty(profile.CatFurColor) ||
                !String.IsNullOrEmpty(profile.CatCollarColor) || !String.IsNullOrEmpty(profile.CatAccessory) ||
                profile.CatMeowEnabled.HasValue || profile.CatMeowVolume.HasValue ||
                profile.CharacterBuddyEnabled.HasValue || profile.CatRiderEnabled.HasValue ||
                !String.IsNullOrEmpty(profile.ShotgunMode) ||
                profile.ShotgunSoundEnabled.HasValue || profile.ShotgunSoundVolume.HasValue;
            bool hasCompleteCatSettings = profile.CatEnabled.HasValue && profile.CatSize.HasValue &&
                profile.CatFollowSpeed.HasValue && !String.IsNullOrEmpty(profile.CatFurColor) &&
                !String.IsNullOrEmpty(profile.CatCollarColor) && !String.IsNullOrEmpty(profile.CatAccessory);
            if (hasCatSettings && !hasCompleteCatSettings)
                throw new InvalidDataException("The selected profile contains incomplete cat settings.");
            if (hasCompleteCatSettings)
                ValidateCatSettings(ProfileCatSettings(profile));
        }

        private static Color ParseProfileColor(string value)
        {
            int rgb;
            if (value == null || value.Length != 7 || value[0] != '#' ||
                !Int32.TryParse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                throw new InvalidDataException("The selected profile contains an invalid taskbar color.");
            return Color.FromArgb((rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff);
        }

        private void LoadProfiles()
        {
            profiles = new List<CustomizationProfile>();
            if (!File.Exists(profileFile))
            {
                RefreshProfileChoices(null);
                return;
            }

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(List<CustomizationProfile>));
                using (FileStream stream = File.OpenRead(profileFile))
                    profiles = (List<CustomizationProfile>)serializer.Deserialize(stream);
                if (profiles == null)
                    throw new InvalidDataException("The profile file did not contain a valid profile list.");
                foreach (CustomizationProfile profile in profiles)
                    ValidateProfile(profile);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidDataException("DeskCus could not read the saved profiles. The profile file may be damaged.", ex);
            }
            RefreshProfileChoices(null);
        }

        private void SaveProfilesToDisk()
        {
            string directory = Path.GetDirectoryName(profileFile);
            Directory.CreateDirectory(directory);
            XmlSerializer serializer = new XmlSerializer(typeof(List<CustomizationProfile>));
            using (FileStream stream = File.Create(profileFile))
                serializer.Serialize(stream, profiles);
        }

        private void RefreshProfileChoices(string selectName)
        {
            profileChoice.Items.Clear();
            foreach (CustomizationProfile profile in profiles)
            {
                profileChoice.Items.Add(profile);
                if (selectName != null && String.Equals(profile.Name, selectName, StringComparison.OrdinalIgnoreCase))
                    profileChoice.SelectedItem = profile;
            }
            if (profileChoice.SelectedIndex < 0 && profileChoice.Items.Count > 0)
                profileChoice.SelectedIndex = 0;
            profileChoice.DisplayMember = "Name";
        }

        private void OpenTarget(string target, string arguments)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target, arguments) { UseShellExecute = true });
        }

        private void OpenTarget(string target)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
        }

        private void SetStatus(string message)
        {
            status.Text = message;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs args)
                {
                    ShowError(args.Exception.Message);
                };
                Application.Run(new DeskCusForm());
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowError(ex.Message);
            }
            catch (SecurityException ex)
            {
                ShowError(ex.Message);
            }
            catch (IOException ex)
            {
                ShowError(ex.Message);
            }
            catch (InvalidDataException ex)
            {
                ShowError(ex.Message);
            }
            catch (Win32Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private static void ShowError(string message)
        {
            MessageBox.Show(message, "DeskCus could not complete the operation", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
