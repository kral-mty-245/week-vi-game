using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Diagnostics;

namespace ViceCity
{
    /// <summary>
    /// One input layer for both platforms.
    /// Windows: keyboard + mouse (and an Xbox/PS gamepad when one is connected).
    /// Android: on-screen touch controls (see UI/TouchControls.cs), gamepads also work.
    /// All gameplay code asks GInput instead of UnityEngine.Input.
    /// </summary>
    public static class GInput
    {
        static bool init, mobile;

        /// <summary>True on phones/tablets (or with the -vcTouch QA flag): touch controls are shown.</summary>
        public static bool Mobile
        {
            get
            {
                if (!init)
                {
                    init = true;
                    mobile = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-vcTouch") >= 0 || Linux && PlayerPrefs.GetInt(TouchKey, 0) == 1;
                }
                return mobile;
            }
        }

        /// <summary>7.2: the Linux build (smart boards). -vcLinux plays it on Windows for QA.</summary>
        public static bool Linux { get { return Application.platform == RuntimePlatform.LinuxPlayer || Array.IndexOf(Environment.GetCommandLineArgs(), "-vcLinux") >= 0; } }
        /// <summary>Spare the machine (fewer people, cars, lights, lower resolution): phones and the Linux build.</summary>
        public static bool Light { get { return Mobile || Linux; } }
        public const string TouchKey = "wk_touch";
        /// <summary>The Linux edition that runs from a USB stick (smart boards): no mods there.</summary>
        public static bool UsbEdition { get { if (usbEd < 0) usbEd = Linux && (Environment.GetEnvironmentVariable("WK_PORTABLE") == "1" || System.IO.File.Exists(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../usb.txt"))) ? 1 : 0; return usbEd == 1; } } static int usbEd = -1;
        /// <summary>Linux: has the player picked touch or keyboard + mouse yet?</summary>
        public static bool ControlsChosen { get { return PlayerPrefs.HasKey(TouchKey); } }
        /// <summary>Linux: touch buttons (true) or keyboard + mouse. A change restarts the game, the whole UI is built for one of them.</summary>
        /// <summary>7.2: Linux USB mode. The USB package (marker usb.txt next to the game) keeps its saves,
        /// settings and log on the stick: the game restarts itself once with HOME pointing at "veri" next to it,
        /// then removes the folder the first start left in the real home. oyna.sh does the same without the restart.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void LinuxPortable()
        {
            if (Application.platform != RuntimePlatform.LinuxPlayer) return;
            try
            {
                if (Environment.GetEnvironmentVariable("WK_PORTABLE") == "1") { CleanRealHome(); return; }
                string exe = Environment.GetCommandLineArgs()[0];
                if (!System.IO.Path.IsPathRooted(exe)) exe = System.IO.Path.GetFullPath(exe);
                string dir = System.IO.Path.GetDirectoryName(exe);
                if (!System.IO.File.Exists(System.IO.Path.Combine(dir, "usb.txt"))) return;   // only the USB package (20.x) carries usb.txt
                string home = System.IO.Path.Combine(dir, "veri");
                System.IO.Directory.CreateDirectory(home);
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = dir };
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length; i++) psi.Arguments += (i > 1 ? " " : "") + "\"" + args[i].Replace("\"", "\\\"") + "\"";
                string realHome = Environment.GetEnvironmentVariable("HOME") ?? "";
                var env = psi.EnvironmentVariables;
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("XAUTHORITY"))) env["XAUTHORITY"] = realHome + "/.Xauthority";
                env["WK_REALCFG"] = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? (realHome + "/.config");
                env["HOME"] = home; env["XDG_CONFIG_HOME"] = home + "/.config"; env["XDG_CACHE_HOME"] = home + "/.cache"; env["XDG_DATA_HOME"] = home + "/.local/share";
                env["WK_PORTABLE"] = "1";
                Process.Start(psi);
                Application.Quit();
                Environment.Exit(0);
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[USB] " + e.Message); }
        }

        /// <summary>True when the folder holds only what Unity writes at start-up: no saves, nobody ever played from it.</summary>
        static bool OnlyLeftovers(string dir)
        {
            if (System.IO.Directory.GetDirectories(dir).Length > 0) return false;
            foreach (string f in System.IO.Directory.GetFiles(dir))
            {
                string n = System.IO.Path.GetFileName(f);
                if (n == "Player.log" || n == "Player-prev.log") continue;
                if (n == "prefs" && !System.IO.File.ReadAllText(f).Contains(TouchKey)) continue;
                return false;
            }
            return true;
        }

        /// <summary>Removes WeeK's own folder that a direct (non-USB-mode) start wrote into the real home.</summary>
        static void CleanRealHome()
        {
            string cfg = Environment.GetEnvironmentVariable("WK_REALCFG");
            if (string.IsNullOrEmpty(cfg)) return;
            string companyName = Application.companyName, productName = Application.productName;
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(6000);
                try
                {
                    string company = System.IO.Path.Combine(cfg, "unity3d", companyName);
                    string product = System.IO.Path.Combine(company, productName);
                    if (System.IO.Directory.Exists(product) && OnlyLeftovers(product)) System.IO.Directory.Delete(product, true);
                    foreach (string d in new[] { company, System.IO.Path.Combine(cfg, "unity3d") })
                        if (System.IO.Directory.Exists(d) && System.IO.Directory.GetFileSystemEntries(d).Length == 0) System.IO.Directory.Delete(d);
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        public static void SetTouch(bool on)
        {
            PlayerPrefs.SetInt(TouchKey, on ? 1 : 0); PlayerPrefs.Save();
            if (on == Mobile) return;
            try
            {
                // the same arguments again: a board that needs -force-vulkan needs it after the restart too
                string[] args = Environment.GetCommandLineArgs();
                var psi = new ProcessStartInfo(args[0]) { UseShellExecute = false };
                for (int i = 1; i < args.Length; i++) psi.Arguments += (i > 1 ? " " : "") + "\"" + args[i].Replace("\"", "\\\"") + "\"";
                Process.Start(psi);
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Linux] restart: " + e.Message); }
            Application.Quit();
        }

        /// <summary>
        /// On touch builds Unity turns every finger into a fake mouse (first finger = left button, its drag = Mouse X/Y,
        /// a held finger can even read as the right button). That made the joystick thumb turn the camera, fire and
        /// zoom into aim. On mobile the mouse is ignored: touch input only arrives through TouchControls.
        /// </summary>
        static bool UseMouse { get { return !Mobile; } }

        public static bool PadConnected { get { return Pad != null; } }

        /// <summary>
        /// Some phones (Xiaomi/Redmi "game turbo", fingerprint sensors, stylus drivers) register a fake gamepad whose
        /// buttons fire on screen touches: it opened the map, jumped straight out of cars and stole menu scrolling.
        /// On touch builds every gamepad/joystick device is switched off, so only TouchControls drive the game.
        /// </summary>
        static bool padsOff;
        static Gamepad Pad
        {
            get
            {
                if (!Mobile) { Gamepad cur = Gamepad.current; return cur != null && WheelSupport.Owns(cur) ? null : cur; }
                if (!padsOff)
                {
                    padsOff = true;
                    foreach (var d in InputSystem.devices) KillPad(d);
                    InputSystem.onDeviceChange += (d, ch) => { if (ch == InputDeviceChange.Added || ch == InputDeviceChange.Reconnected || ch == InputDeviceChange.Enabled) KillPad(d); };
                }
                return null;
            }
        }
        static void KillPad(InputDevice d)
        {
            if ((d is Gamepad || d is Joystick) && d.enabled) { try { InputSystem.DisableDevice(d); } catch (Exception) { } }
        }

        // ------------------------------------------------------------------ touch state (written by TouchControls)

        public static Vector2 Stick;                 // virtual joystick, -1..1
        public static bool Gas, Brake;               // vehicle pedals
        static Vector2 pendingLook;
        static Vector2 lookFrame; static int lookLatch = -1;
        static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        static readonly Dictionary<KeyCode, int> pressed = new Dictionary<KeyCode, int>();
        static bool fireHeld, aimHeld;
        static int firePress = -10, phonePress = -10;

        public static void SetHeld(KeyCode k, bool on) { if (on) held.Add(k); else held.Remove(k); }
        /// <summary>A one-shot press: GetKeyDown reports it on the next frame (all readers see it exactly once).</summary>
        public static void Tap(KeyCode k) { pressed[k] = Time.frameCount; }
        public static void SetFire(bool on) { if (on && !fireHeld) firePress = Time.frameCount; fireHeld = on; }
        public static void SetAim(bool on) { aimHeld = on; }
        public static bool AimHeld { get { return aimHeld; } }
        public static void TapPhone() { phonePress = Time.frameCount; }
        public static void AddLook(Vector2 pixels)
        {
            // nobody read the camera for a while (map / menu open): drop the old drag so the view doesn't jump on return
            if (lookLatch < Time.frameCount - 2) pendingLook = Vector2.zero;
            pendingLook += pixels;
        }

        public static void ResetTouch()
        {
            Stick = Vector2.zero; Gas = Brake = false; fireHeld = aimHeld = false;
            held.Clear();
        }

        // ------------------------------------------------------------------ gamepad mapping

        static bool InCar { get { return GameManager.I != null && GameManager.I.InVehicle; } }

        static UnityEngine.InputSystem.Controls.ButtonControl PadButton(KeyCode k)
        {
            Gamepad g = Pad;
            if (g == null) return null;
            switch (k)
            {
                case KeyCode.Space: case KeyCode.Return: return g.buttonSouth;    // A: jump / handbrake / confirm
                case KeyCode.E: return g.buttonWest;                              // X: interact / enter-exit
                case KeyCode.C: return g.buttonEast;                              // B: crouch
                case KeyCode.Q: return g.buttonNorth;                             // Y: next weapon
                case KeyCode.R: return g.leftShoulder;                            // LB: reload
                case KeyCode.LeftShift: return g.rightShoulder;                   // RB: sprint / nitro
                case KeyCode.Escape: return g.startButton;                        // Start: pause
                case KeyCode.M: return g.selectButton;                            // Back: map
                case KeyCode.Tab: return g.rightStickButton;                      // R3: camera
                case KeyCode.B: return g.leftStickButton;                         // L3: first / third person
                case KeyCode.H: return g.dpad.up;                                 // D-pad up: horn
                case KeyCode.Comma: return g.dpad.left;                           // radio
                case KeyCode.Period: return g.dpad.right;
            }
            return null;
        }

        public static bool GetKey(KeyCode k)
        {
            if (WheelSupport.Busy) return false;
            if (Input.GetKey(k) || held.Contains(k) || WheelSupport.Key(k, false)) return true;
            var b = PadButton(k);
            return b != null && b.isPressed;
        }

        static UnityEngine.InputSystem.Controls.KeyControl OeKey()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return null;
            UnityEngine.InputSystem.Controls.KeyControl k = null;
            try { k = kb.FindKeyOnCurrentKeyboardLayout("ö"); } catch (Exception) { }
            return k ?? kb.commaKey;   // Turkish Q: Ö sits on the physical comma key
        }
        /// <summary>The Turkish Ö key (held).</summary>
        public static bool KeyOe() { var k = OeKey(); return k != null && k.isPressed; }
        public static bool KeyOeDown() { var k = OeKey(); return k != null && k.wasPressedThisFrame; }

        public static bool GetKeyDown(KeyCode k)
        {
            if (WheelSupport.Busy || WheelSupport.Asking && (k == KeyCode.Escape || k == KeyCode.Return)) return false;
            if (Input.GetKeyDown(k) || WheelSupport.Key(k, true)) return true;
            int f;
            if (pressed.TryGetValue(k, out f) && Time.frameCount == f + 1) return true;
            var b = PadButton(k);
            if (b != null && b.wasPressedThisFrame) return true;
            // in menus (cursor free) circle backs out like Esc
            if (k == KeyCode.Escape && Pad != null && !Mobile && Cursor.lockState != CursorLockMode.Locked && PadSupport.BackPressed(Pad)) return true;
            return false;
        }

        /// <summary>Phone toggle: Ctrl+O on the keyboard, the phone button on touch, D-pad down on a gamepad.</summary>
        public static bool PhoneDown()
        {
            if (Time.frameCount == phonePress + 1 || WheelSupport.PhoneDown) return true;
            Gamepad g = Pad;
            return g != null && g.dpad.down.wasPressedThisFrame;
        }

        const float Dead = 0.18f;
        static float Dz(float v) { return Mathf.Abs(v) < Dead ? 0f : v; }

        public static float GetAxisRaw(string axis)
        {
            if (WheelSupport.Busy) return 0f;
            float v = WheelSupport.Present ? WheelSupport.Keys(axis) : Input.GetAxisRaw(axis);
            if (WheelSupport.On) v += axis == "Horizontal" ? (InCar ? WheelSupport.Steer : 0f) : axis == "Vertical" ? WheelSupport.Gas - WheelSupport.Brake : 0f;      // on foot the pedals walk
            Gamepad g = Pad;
            if (axis == "Horizontal")
            {
                v += Stick.x; if (InCar) v += Comfort.Tilt();
                if (g != null) v += Dz(g.leftStick.x.ReadValue());
            }
            else if (axis == "Vertical")
            {
                v += Stick.y + (Gas ? 1f : 0f) - (Brake ? 1f : 0f);
                if (g != null)
                {
                    v += Dz(g.leftStick.y.ReadValue());
                    if (InCar) v += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
                }
            }
            if (FunModes.Mirror && axis == "Horizontal") v = -v;
            return Mathf.Clamp(v, -1f, 1f);
        }

        /// <summary>Mouse X / Mouse Y: mouse delta, touch-drag camera and the gamepad's right stick, in "mouse units" per frame.</summary>
        public static float GetAxis(string axis)
        {
            bool x = axis == "Mouse X";
            bool y = axis == "Mouse Y";
            if (!x && !y) return Input.GetAxis(axis);
            LatchLook();
            if (LookBlocked) return 0f;
            float look = (UseMouse ? Input.GetAxis(axis) : 0f) + (x ? lookFrame.x : lookFrame.y); return x && FunModes.Mirror ? -look : look;
        }

        /// <summary>While the radio wheel is open the mouse / right stick pick a station instead of turning the camera.</summary>
        public static bool LookBlocked;

        static void LatchLook()
        {
            if (lookLatch == Time.frameCount) return;
            lookLatch = Time.frameCount;
            lookFrame = pendingLook / Mathf.Max(1f, Screen.height) * 80f;   // a full-height swipe = 80 mouse units
            pendingLook = Vector2.zero;
            if (WheelSupport.On && !InCar && !WheelSupport.Menu) lookFrame += WheelSupport.Cross * (Time.unscaledDeltaTime * 60f * 1.1f * GameSettings.PadLook);
            Gamepad g = Pad;
            if (g != null)
            {
                Vector2 r = g.rightStick.ReadValue();
                float k = Time.unscaledDeltaTime * 60f * 1.5f * GameSettings.PadLook;
                lookFrame += new Vector2(Dz(r.x), Dz(r.y) * (GameSettings.PadInvertY ? -1f : 1f)) * k;
            }
        }

        /// <summary>The look delta even while the camera is blocked (used by the radio wheel).</summary>
        public static Vector2 LookDelta()
        {
            LatchLook();
            if (!UseMouse) return lookFrame;
            return new Vector2(Input.GetAxis("Mouse X") + lookFrame.x, Input.GetAxis("Mouse Y") + lookFrame.y);
        }

        public static bool GetMouseButton(int b)
        {
            if (WheelSupport.Busy) return false;
            if (UseMouse && Input.GetMouseButton(b) || b < 2 && WheelSupport.Key(b == 0 ? KeyCode.Mouse0 : KeyCode.Mouse1, false)) return true;
            if (b == 0)
            {
                if (fireHeld) return true;
                Gamepad g = Pad;
                return g != null && (InCar ? g.buttonEast.isPressed : g.rightTrigger.ReadValue() > 0.5f);
            }
            if (b == 1)
            {
                if (aimHeld) return true;
                Gamepad g = Pad;
                return g != null && (InCar ? g.leftShoulder.isPressed : g.leftTrigger.ReadValue() > 0.4f);
            }
            return false;
        }

        public static bool GetMouseButtonDown(int b)
        {
            if (WheelSupport.Busy) return false;
            if (UseMouse && Input.GetMouseButtonDown(b) || b == 0 && WheelSupport.Key(KeyCode.Mouse0, true)) return true;
            if (b == 0)
            {
                if (Time.frameCount == firePress + 1) return true;
                Gamepad g = Pad;
                return g != null && (InCar ? g.buttonEast.wasPressedThisFrame : g.rightTrigger.wasPressedThisFrame);
            }
            return false;
        }

        public static Vector2 mouseScrollDelta { get { return UseMouse ? Input.mouseScrollDelta : Vector2.zero; } }

        // ------------------------------------------------------------------ help texts

        public static string HelpText()
        {
            if (Mobile)
                return "SOL JOYSTICK  hareket / direksiyon\nSAĞ EKRAN  kamerayı çevir\nATEŞ · NİŞAN · ZIPLA · KOŞ · EĞİL  düğmeleri\nEYLEM  etkileşim / araca bin-in\nARAÇTA: NİŞAN + ATEŞ pencereden ateş · RADYO istasyon seçici\nHARİTA: iki parmakla yakınlaştır, sürükle\nTELEFON · HARİTA · DURAKLAT  üstteki düğmeler\nSOHBET  şehir sohbeti, özel mesaj · MİK  sesli sohbet";
            string s = "WASD  hareket   ·   SHIFT  koş / nitro\nE  etkileşim / araca bin-in\nARAÇTA: Q (basılı tut) radyo seçici   ·   SAĞ TIK nişan + sol tık ateş\nCTRL+O ya da ORTA TEKERLEK  telefon   ·   L  fener   ·   N  dürbün   ·   X  (basılı tut) el hareketleri   ·   M  harita (tekerlek yakınlaştır, sürükle kaydır)\nTAB  birinci/üçüncü şahıs\nF5 / F9  kaydet / yükle   ·   ESC  duraklat\nT  online sohbet / özel mesaj   ·   V  mikrofon aç-kapa (sesli sohbet)";
            if (PadConnected && PadSupport.ShowPs) return PadSupport.HelpText();
            if (PadConnected) s +="\n\nKOL: sol çubuk hareket · sağ çubuk kamera · RT ateş / gaz · LT nişan / fren\nA zıpla · X etkileşim · B eğil · Y silah · LB şarjör · RB koş · D-pad aşağı telefon";
            return s;
        }
    }
}
