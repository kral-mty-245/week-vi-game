using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace ViceCity
{
    /// <summary>One chat line (city channel or a private message).</summary>
    public class ChatLine
    {
        public string From;        // display name
        public string FromId;      // UGS player id ("" for system lines)
        public string Text;
        public bool Mine;
        public bool Private;
        public string PeerId;      // private: the other player's id
        public string PeerName;
        public DateTime Time;
    }

    /// <summary>A player who is in the city channel right now.</summary>
    public class OnlinePlayer
    {
        public string Id;
        public string Name;
        public bool Speaking;
    }

    /// <summary>
    /// Online layer, built on Unity Gaming Services: anonymous sign-in (Authentication) and Vivox for the city
    /// chat channel, private messages and voice chat. Everything here is optional: when the services are not
    /// reachable (offline, Vivox not enabled on the dashboard, missing native library) the game just runs
    /// single-player and the chat panel shows why.
    /// </summary>
    public class OnlineService : MonoBehaviour
    {
        public static OnlineService I;

        public const string CityChannel = "week-vi-sehir";
        const int MaxLines = 120;

        public enum State { Off, Connecting, Online, Failed }
        public State Status { get; private set; }
        public string StatusText { get; private set; }
        public string MyId { get; private set; }
        public string MyName { get; private set; }
        public bool MicOn { get; private set; }

        public readonly List<ChatLine> CityLines = new List<ChatLine>();
        public readonly List<ChatLine> PrivateLines = new List<ChatLine>();
        public readonly List<OnlinePlayer> Players = new List<OnlinePlayer>();

        /// <summary>Raised on the main thread for every new line (also the player's own).</summary>
        public event Action<ChatLine> LineAdded;
        /// <summary>Raised when the player list, the speaking state or the connection state changes.</summary>
        public event Action Changed;

        bool busy, hooked, again;   // again: the player wants the chat while the quiet sign-in is still running

        public static OnlineService Ensure()
        {
            if (I != null) return I;
            GameObject go = new GameObject("OnlineService");
            DontDestroyOnLoad(go);
            I = go.AddComponent<OnlineService>();
            I.Status = State.Off;
            I.StatusText = "Çevrimdışı";
            return I;
        }

        void OnDestroy() { if (I == this) I = null; Unhook(); }

        // ------------------------------------------------------------------ connect

        /// <summary>Signs in and joins the city channel. Safe to call again (retry after a failure).</summary>
        public async void Connect()
        {
            if (busy) { if (quiet) quiet = false; else if (Status == State.Off) again = true; return; } if (Status == State.Online) return;
            // browser version (lite): no Relay/Vivox over WebSockets yet, it is single-player only
            if (Application.platform == RuntimePlatform.WebGLPlayer) { SetStatus(State.Failed, "Tarayıcı sürümünde online yok"); return; }
            busy = true; bool only = quiet; quiet = false;
            string step = "auth";
            if (!only) SetStatus(State.Connecting, "Bağlanıyor...");
            try
            {
                if (Application.internetReachability == NetworkReachability.NotReachable)
                    throw new Exception("İnternet bağlantısı yok");

                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    // QA (-vcProfile=name): a separate sign-in per window, so two copies on one PC are two players
                    string profile = null;
                    foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("-vcProfile=")) profile = a.Substring(11);
                    var opts = new InitializationOptions();
                    if (!string.IsNullOrEmpty(profile)) opts.SetProfile(profile);
                    await UnityServices.InitializeAsync(opts);
                }
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                MyId = AuthenticationService.Instance.PlayerId;
                MyName = DisplayName();

                step = "vivox";
                await VivoxService.Instance.InitializeAsync(new VivoxConfigurationOptions
                {
                    // Android: by default Vivox gives the mic away whenever another app (e.g. the "Ok Google" hotword) listens,
                    // which made the voice cut out at random. Keep it.
                    MobileRecordingConflictAvoidance = false,
                    DisableAudioDucking = true,                 // the game sound does not get squashed while someone talks
                    DynamicVoiceProcessingSwitching = true,     // hardware echo cancelling where the phone has it, software otherwise
                    EnableFastNetworkChangeDetection = true,    // Wi-Fi <-> mobile data switch reconnects quickly
                });
                Hook();
                step = "login";
                if (!VivoxService.Instance.IsLoggedIn)
                    await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = MyName });

                if (only) { Debug.Log("[Online] davetler dinleniyor"); return; }
                ApplyVoiceProcessing();
                // the microphone stays closed until the player opens it
                VivoxService.Instance.MuteInputDevice(); HearLevel();
                MicOn = false;
                await HoldMic(false);

#if UNITY_ANDROID && !UNITY_EDITOR
                // ask before the first voice channel opens, so the phone's microphone works from the start
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                {
                    var cb = new UnityEngine.Android.PermissionCallbacks();
                    cb.PermissionGranted += _ => RestartCapture(false);
                    UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone, cb);
                }
#endif
                await VivoxService.Instance.JoinGroupChannelAsync(CityChannel, ChatCapability.TextAndAudio);
                SetStatus(State.Online, "Çevrimiçi");
                RefreshPlayers(); foreach (Friends.Person bl in Friends.Blocked) BlockVoice(bl.id, true);
                AddSystem("Şehir sohbetine bağlandın. Adın: " + MyName);
                PushService.Ensure().Begin();   // phone notifications for private messages
                LoadHistory();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] connect failed at " + step + ": " + e);
                // Vivox swallows its own start-up error and the next call then hits a null: name the real cause
                string why = step == "vivox" && !(e is DllNotFoundException)
                    ? "sohbet sunucusu (Vivox) bu projede henüz etkin değil"
                    : Friendly(e);
                if (!only) SetStatus(State.Failed, "Bağlanamadı: " + why);
            }
            finally { busy = false; if (only && again) { again = false; Connect(); } }
        }

        /// <summary>How loud the friends' voices are (KONUŞMA in the settings).</summary>
        public static void HearLevel()
        {
            try { if (VivoxService.Instance != null && VivoxService.Instance.IsLoggedIn) VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-50f, 0f, Mathf.Sqrt(GameSettings.VoiceVolume)))); } catch (System.Exception e) { Debug.LogWarning("[Online] ses: " + e.Message); }
        }
        public async void Disconnect()
        {
            if (Status == State.Off) return;
            try
            {
                if (VivoxService.Instance != null && VivoxService.Instance.IsLoggedIn)
                {
                    await VivoxService.Instance.LeaveAllChannelsAsync();
                    await VivoxService.Instance.LogoutAsync();
                }
            }
            catch (Exception e) { Debug.LogWarning("[Online] logout: " + e.Message); }
            MicOn = false;
            Players.Clear();
            SetStatus(State.Off, "Çevrimdışı");
        }

        /// <summary>7.11: out of the city chat but still signed in, so that an invitation reaches a player who plays alone.</summary>
        public async void GoQuiet()
        {
            if (Status == State.Off) return; if (MicOn) SetMic(false); Players.Clear(); gameVoice = null; SetStatus(State.Off, "Çevrimdışı");
            try { if (VivoxService.Instance != null && VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.LeaveAllChannelsAsync(); } catch (Exception e) { Debug.LogWarning("[Online] sessiz: " + e.Message); }
        }
        /// <summary>Signs in without entering the chat (only to hear invitations). Nothing is shown if it does not work.</summary>
        public void Listen() { quiet = true; Connect(); }
        bool quiet;
        /// <summary>A short private signal: no copy in the own chat and no phone notification.</summary>
        public async void SendSignal(string playerId, string text)
        {
            try { if (!string.IsNullOrEmpty(playerId) && VivoxService.Instance != null && VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.SendDirectTextMessageAsync(playerId, Clean(text)); } catch (Exception e) { Debug.LogWarning("[Online] isaret: " + e.Message); }
        }

        async void LoadHistory()
        {
            try
            {
                var history = await VivoxService.Instance.GetChannelTextMessageHistoryAsync(CityChannel, 25);
                if (history == null || history.Count == 0) return;
                var old = new List<ChatLine>();
                foreach (VivoxMessage m in history) old.Add(FromVivox(m, false));
                old.Sort((a, b) => a.Time.CompareTo(b.Time));
                // older lines go before the "connected" line
                CityLines.InsertRange(0, old);
                Trim(CityLines);
                if (Changed != null) Changed();
            }
            catch (Exception e) { Debug.Log("[Online] no history: " + e.Message); }
        }

        void OnApplicationPause(bool paused)
        {
            // phones kill background sockets anyway: close the mic when the game goes to the background
            if (paused && MicOn) SetMic(false);
        }

        // ------------------------------------------------------------------ send

        public async void SendCity(string text)
        {
            text = Clean(text);
            if (text.Length == 0 || Status != State.Online) return;
            try { await VivoxService.Instance.SendChannelTextMessageAsync(CityChannel, text); }
            catch (Exception e) { AddSystem("Mesaj gönderilemedi: " + Friendly(e)); }
        }

        public async void SendPrivate(string playerId, string playerName, string text)
        {
            text = Clean(text);
            if (text.Length == 0 || Status != State.Online || string.IsNullOrEmpty(playerId)) return;
            try
            {
                await VivoxService.Instance.SendDirectTextMessageAsync(playerId, text);
                // Vivox does not echo direct messages back to the sender: add our own copy
                Add(new ChatLine { From = MyName, FromId = MyId, Text = text, Mine = true, Private = true, PeerId = playerId, PeerName = playerName, Time = DateTime.Now });
                // and a phone notification, in case their game is closed
                PushService.Ensure().NotifyPrivate(playerId, MyName, text);
            }
            catch (Exception e) { AddSystem("Özel mesaj gönderilemedi: " + Friendly(e)); }
        }

        // ------------------------------------------------------------------ voice

        /// <summary>Opens / closes the microphone. On Android the permission is asked the first time.</summary>
        public void SetMic(bool on)
        {
            if (Status != State.Online) { MicOn = false; return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (on && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                var cb = new UnityEngine.Android.PermissionCallbacks();
                // Vivox opens the phone's microphone when it joins a channel: if the permission came later, that
                // capture is silent (only people who had the permission before joining were heard). Restart it.
                cb.PermissionGranted += _ => RestartCapture(true);
                cb.PermissionDenied += _ => AddSystem("Mikrofon izni verilmedi. Telefon ayarlarından izin verebilirsin.");
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone, cb);
                return;
            }
#endif
            try
            {
                if (on) VivoxService.Instance.UnmuteInputDevice(); else VivoxService.Instance.MuteInputDevice();
                MicOn = on;
                _ = HoldMic(on);
            }
            catch (Exception e) { MicOn = false; AddSystem("Mikrofon açılamadı: " + Friendly(e)); }
            if (Changed != null) Changed();
        }

        public void ToggleMic() { SetMic(!MicOn); }

        /// <summary>PC: a muted Vivox still keeps the microphone open, which can silence a WhatsApp or Discord call.
        /// While our microphone is off no device is selected at all; the player's own one comes back when it is opened.</summary>
        async System.Threading.Tasks.Task HoldMic(bool hold)
        {
#if UNITY_STANDALONE
            try
            {
                VivoxInputDevice none = null, normal = null, now = VivoxService.Instance.ActiveInputDevice;
                foreach (VivoxInputDevice d in VivoxService.Instance.AvailableInputDevices)
                {
                    if (d.DeviceID == "No Device" || d.DeviceName == "No Device") none = d;
                    else if (normal == null || d.DeviceID == keptMic || string.IsNullOrEmpty(keptMic) && d.DeviceName == "Default System Device") normal = d;
                }
                bool isNone = none != null && now != null && now.DeviceID == none.DeviceID;
                if (!hold) { if (now != null && !isNone) keptMic = now.DeviceID; if (none != null && !isNone) await VivoxService.Instance.SetActiveInputDeviceAsync(none); }
                else if (normal != null && (now == null || isNone)) await VivoxService.Instance.SetActiveInputDeviceAsync(normal);
                Debug.Log("[Online] microphone " + (hold ? "taken" : "released") + ": " + (VivoxService.Instance.ActiveInputDevice != null ? VivoxService.Instance.ActiveInputDevice.DeviceName : "-"));
            }
            catch (Exception e) { Debug.LogWarning("[Online] microphone device: " + e.Message); }
#else
            await System.Threading.Tasks.Task.CompletedTask;
#endif
        }
#if UNITY_STANDALONE
        string keptMic = "";
#endif

        /// <summary>After the microphone permission arrives: re-select the input device and rejoin the voice channels.</summary>
        /// <summary>Clean voice: noise suppression, automatic gain and echo cancelling (phone speaker -> mic loop).</summary>
        void ApplyVoiceProcessing()
        {
            try
            {
                var a = VivoxService.Instance.VivoxGlobalAudioSettings;
                if (a == null) return;
                a.NoiseSuppressionEnabled = true;
                a.AutomaticGainControlEnabled = true;
                a.VivoxAcousticEchoCancellationEnabled = true;
#if UNITY_ANDROID || UNITY_IOS
                a.PlatformAcousticEchoCancellationEnabled = true;    // the phone's own echo canceller handles the loud speaker best
#else
                a.PlatformAcousticEchoCancellationEnabled = false;
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Voice] audio settings: " + e.Message); }
        }

        async void RestartCapture(bool micOn)
        {
            try
            {
                var dev = VivoxService.Instance.ActiveInputDevice;
                if (dev != null) await VivoxService.Instance.SetActiveInputDeviceAsync(dev);
                await VivoxService.Instance.LeaveChannelAsync(CityChannel);
                await VivoxService.Instance.JoinGroupChannelAsync(CityChannel, ChatCapability.TextAndAudio);
                if (!string.IsNullOrEmpty(gameVoice))
                {
                    string ch = gameVoice;
                    await VivoxService.Instance.LeaveChannelAsync(ch);
                    await VivoxService.Instance.JoinGroupChannelAsync(ch, ChatCapability.AudioOnly);
                    await VivoxService.Instance.SetChannelTransmissionModeAsync(TransmissionMode.Single, ch);
                }
                RefreshPlayers();
            }
            catch (Exception e) { Debug.LogWarning("[Online] restart capture: " + e.Message); }
            SetMic(micOn);
        }

        // ------------------------------------------------------------------ voice for an online game

        string gameVoice;      // voice channel of the current online game ("" = none)

        /// <summary>
        /// In an online game the microphone talks into that game's own voice channel: everyone in the game hears
        /// everyone, wherever they are in the city. (The positional channel used before was silent for anyone whose
        /// 3D position had not been sent yet.) The city channel keeps its text but stops getting our voice.
        /// </summary>
        public async void JoinGameVoice(string sessionId)
        {
            if (Status != State.Online || string.IsNullOrEmpty(sessionId)) return;
            string ch = "week-vi-oyun-" + sessionId;
            if (ch.Length > 60) ch = ch.Substring(0, 60);
            try
            {
                if (!string.IsNullOrEmpty(gameVoice)) await VivoxService.Instance.LeaveChannelAsync(gameVoice);
                await VivoxService.Instance.JoinGroupChannelAsync(ch, ChatCapability.AudioOnly);
                gameVoice = ch;
                await VivoxService.Instance.SetChannelTransmissionModeAsync(TransmissionMode.Single, ch);
                AddSystem("Oyun sesli sohbeti açık: MİK'e bas, oyundaki herkes seni duyar.");
            }
            catch (Exception e) { Debug.LogWarning("[Online] game voice: " + e.Message); gameVoice = null; }
        }

        /// <summary>7.7: only the players nearby are heard, or everybody; in cars everybody hears everybody, like a radio.</summary>
        public static bool NearVoice { get { return PlayerPrefs.GetInt("vc_yakin_ses", 0) == 1; } set { PlayerPrefs.SetInt("vc_yakin_ses", value ? 1 : 0); PlayerPrefs.Save(); } }
        float hearAt; void Hear()
        {
            if (Time.unscaledTime < hearAt || string.IsNullOrEmpty(gameVoice) || NetSession.I == null) return; hearAt = Time.unscaledTime + 0.3f;
            try
            {
                System.Collections.ObjectModel.ReadOnlyCollection<VivoxParticipant> all; if (VivoxService.Instance == null || !VivoxService.Instance.ActiveChannels.TryGetValue(gameVoice, out all)) return; GameManager g = GameManager.I;
                foreach (VivoxParticipant p in all)
                {
                    if (p == null || p.IsSelf) continue; int vol = 0; if (NearVoice && NetSession.Playing && g.Player != null) foreach (RemotePlayer r in NetSession.I.Remotes) if (r != null && r.HasState && (p.DisplayName ?? "").StartsWith(r.DisplayName)) { bool radio = g.InVehicle && r.InCar; float d = Vector3.Distance(r.transform.position, g.Player.transform.position); vol = radio ? 0 : -Mathf.RoundToInt(Mathf.InverseLerp(10f, 60f, d) * 50f); break; }
                    if (Mathf.Abs(p.LocalVolume - vol) > 1) p.SetLocalVolume(vol);
                }
            }
            catch (Exception e) { hearAt = Time.unscaledTime + 5f; Debug.LogWarning("[Online] yakin ses: " + e.Message); }
        }

        public async void LeaveGameVoice()
        {
            if (string.IsNullOrEmpty(gameVoice)) return;
            string ch = gameVoice;
            gameVoice = null;
            try
            {
                await VivoxService.Instance.LeaveChannelAsync(ch);
                if (Status == State.Online) await VivoxService.Instance.SetChannelTransmissionModeAsync(TransmissionMode.Single, CityChannel);
            }
            catch (Exception e) { Debug.LogWarning("[Online] leave game voice: " + e.Message); }
        }

        // ------------------------------------------------------------------ Vivox events

        void Hook()
        {
            if (hooked) return;
            VivoxService.Instance.ChannelMessageReceived += OnChannelMessage;
            VivoxService.Instance.DirectedMessageReceived += OnDirectMessage;
            VivoxService.Instance.ParticipantAddedToChannel += OnParticipant;
            VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipant;
            VivoxService.Instance.LoggedOut += OnLoggedOut;
            hooked = true;
        }

        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            try
            {
                VivoxService.Instance.ChannelMessageReceived -= OnChannelMessage;
                VivoxService.Instance.DirectedMessageReceived -= OnDirectMessage;
                VivoxService.Instance.ParticipantAddedToChannel -= OnParticipant;
                VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipant;
                VivoxService.Instance.LoggedOut -= OnLoggedOut;
            }
            catch (Exception) { }
        }

        void OnChannelMessage(VivoxMessage m) { Add(FromVivox(m, false)); }
        void OnDirectMessage(VivoxMessage m) { Add(FromVivox(m, true)); }

        void OnParticipant(VivoxParticipant p)
        {
            RefreshPlayers();
        }

        void OnLoggedOut()
        {
            if (Status == State.Online) SetStatus(State.Failed, "Bağlantı koptu");
            MicOn = false;
            Players.Clear();
            if (Changed != null) Changed();
        }

        readonly Dictionary<string, VivoxParticipant> tracked = new Dictionary<string, VivoxParticipant>();

        void RefreshPlayers()
        {
            Players.Clear();
            try
            {
                var channels = VivoxService.Instance.ActiveChannels;
                if (channels != null && channels.ContainsKey(CityChannel))
                {
                    foreach (VivoxParticipant p in channels[CityChannel])
                    {
                        if (!tracked.ContainsKey(p.PlayerId))
                        {
                            tracked[p.PlayerId] = p;
                            p.ParticipantSpeechDetected += OnSpeech;
                        }
                        if (p.IsSelf) continue;
                        Players.Add(new OnlinePlayer { Id = p.PlayerId, Name = p.DisplayName, Speaking = p.SpeechDetected });
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Online] players: " + e.Message); }
            Players.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            if (Changed != null) Changed();
        }

        void OnSpeech()
        {
            foreach (OnlinePlayer op in Players)
            {
                VivoxParticipant p;
                if (tracked.TryGetValue(op.Id, out p)) op.Speaking = p.SpeechDetected;
            }
            if (Changed != null) Changed();
        }

        /// <summary>Names of the players talking right now (for the HUD).</summary>
        public string SpeakingNames()
        {
            string s = null;
            foreach (OnlinePlayer p in Players)
                if (p.Speaking) s = s == null ? p.Name : s + ", " + p.Name;
            return s;
        }

        // ------------------------------------------------------------------ helpers

        ChatLine FromVivox(VivoxMessage m, bool direct)
        {
            bool mine = m.FromSelf || (!string.IsNullOrEmpty(MyId) && m.SenderPlayerId == MyId);
            DateTime t = DateTime.Now;
            try { t = m.ReceivedTime.ToLocalTime(); } catch (Exception) { }
            return new ChatLine
            {
                From = string.IsNullOrEmpty(m.SenderDisplayName) ? "Oyuncu" : m.SenderDisplayName,
                FromId = m.SenderPlayerId,
                Text = m.MessageText,
                Mine = mine,
                Private = direct,
                PeerId = direct ? m.SenderPlayerId : null,
                PeerName = direct ? m.SenderDisplayName : null,
                Time = t,
            };
        }

        /// <summary>7.11: the voice of a blocked person is switched off too.</summary>
        public async void BlockVoice(string id, bool on)
        {
            try { if (VivoxService.Instance == null || !VivoxService.Instance.IsLoggedIn) return; if (on) await VivoxService.Instance.BlockPlayerAsync(id); else await VivoxService.Instance.UnblockPlayerAsync(id); }
            catch (Exception e) { Debug.LogWarning("[Online] block: " + e.Message); }
        }

        void Add(ChatLine l)
        {
            if (!l.Mine && Friends.IsBlocked(l.FromId)) return; if (Invites.Got(l)) return; if (l.Private) Friends.Keep(l);
            List<ChatLine> list = l.Private ? PrivateLines : CityLines;
            list.Add(l);
            Trim(list);
            if (LineAdded != null) LineAdded(l);
        }

        public void AddSystem(string text)
        {
            Add(new ChatLine { From = "", FromId = "", Text = text, Time = DateTime.Now });
        }

        static void Trim(List<ChatLine> list) { if (list.Count > MaxLines) list.RemoveRange(0, list.Count - MaxLines); }

        void SetStatus(State s, string text)
        {
            Status = s; StatusText = text;
            if (Changed != null) Changed();
        }

        static string Clean(string s)
        {
            if (s == null) return "";
            s = s.Replace("\n", " ").Replace("\r", " ").Trim();
            if (s.Length > 200) s = s.Substring(0, 200);
            return s;
        }

        /// <summary>Vivox display names are ASCII and short: the profile name without Turkish letters plus a 4-digit tag.</summary>
        string DisplayName()
        {
            string n = GameSettings.ProfileName;
            if (string.IsNullOrEmpty(n)) n = "Oyuncu";
            var sb = new System.Text.StringBuilder();
            foreach (char c in n)
            {
                char o = c;
                switch (c)
                {
                    case 'ç': o = 'c'; break; case 'Ç': o = 'C'; break;
                    case 'ğ': o = 'g'; break; case 'Ğ': o = 'G'; break;
                    case 'ı': o = 'i'; break; case 'İ': o = 'I'; break;
                    case 'ö': o = 'o'; break; case 'Ö': o = 'O'; break;
                    case 'ş': o = 's'; break; case 'Ş': o = 'S'; break;
                    case 'ü': o = 'u'; break; case 'Ü': o = 'U'; break;
                }
                if ((o >= 'a' && o <= 'z') || (o >= 'A' && o <= 'Z') || (o >= '0' && o <= '9') || o == '_') sb.Append(o);
                if (sb.Length >= 16) break;
            }
            if (sb.Length == 0) sb.Append("Oyuncu");
            string id = string.IsNullOrEmpty(MyId) ? "0000" : MyId;
            int tag = Math.Abs(id.GetHashCode()) % 10000;
            return sb + "#" + tag.ToString("0000");
        }

        static string Friendly(Exception e)
        {
            string m = e.Message ?? e.GetType().Name;
            string all = e.ToString();
            // no Vivox server in the project config = Vivox was never switched on for this project in the dashboard
            if (all.IndexOf("'server' is null", StringComparison.Ordinal) >= 0 || all.IndexOf("Vivox initialization failed", StringComparison.Ordinal) >= 0)
                return "sesli/yazılı sohbet sunucusu (Vivox) bu projede henüz etkin değil";
            if (all.IndexOf("DllNotFound", StringComparison.Ordinal) >= 0) return "sohbet kütüphanesi bu sürümde yok";
            if (e is DllNotFoundException || e is TypeInitializationException || e is EntryPointNotFoundException)
                return "sesli sohbet kütüphanesi bu sürümde yok";
            if (m.IndexOf("internet", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("İnternet", StringComparison.Ordinal) >= 0) return m;
            if (m.IndexOf("vivox", StringComparison.OrdinalIgnoreCase) >= 0 && m.IndexOf("not", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Vivox panelde etkin değil";
            if (m.Length > 90) m = m.Substring(0, 90) + "...";
            return m;
        }
    }
}
