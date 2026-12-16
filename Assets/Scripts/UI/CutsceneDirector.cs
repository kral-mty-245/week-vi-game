using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>Camera direction, actor staging and dialogue playback for the opening and missions.</summary>
    public class CutsceneDirector : MonoBehaviour
    {
        public CutsceneUI UI;
        public bool Playing { get; private set; }

        private bool skip;
        private Camera cam;
        private CameraRig rig;
        private readonly List<CharacterRig> actors = new List<CharacterRig>();
        private readonly List<GameObject> props = new List<GameObject>();
        private Coroutine routine;

        public void Init(CutsceneUI ui, Camera camera)
        {
            UI = ui;
            cam = camera != null ? camera : Camera.main;
            rig = cam != null ? cam.GetComponent<CameraRig>() : null;
        }

        public void PlayIntro()
        {
            if (Playing) return;
            routine = StartCoroutine(IntroRoutine());
        }

        public void PlayDialogue(List<DialogueLine> lines, Action onDone)
        {
            if (Playing) { if (onDone != null) onDone(); return; }
            routine = StartCoroutine(DialogueRoutine(lines, onDone));
        }

        public void RequestSkip()
        {
            skip = true;
            if (UI != null) UI.RequestSkip();
        }

        public void Shake(float amount)
        {
            if (CameraRig.Instance != null) CameraRig.Instance.Shake(amount);
        }

        /// <summary>Hard stop used by the -vcNoCine QA path; clears every overlay and camera override.</summary>
        public void Abort()
        {
            StopAllCoroutines();
            routine = null;
            skip = true;
            Playing = false;
            for (int i = 0; i < actors.Count; i++) if (actors[i] != null) Destroy(actors[i].gameObject);
            actors.Clear();
            for (int i = 0; i < props.Count; i++) if (props[i] != null) Destroy(props[i]);
            props.Clear();
            ResetEffects();
            if (UI != null) { UI.Hide(); UI.SetLetterbox(false, true); }
            if (rig != null) rig.SetCinematic(false);
            if (cam != null) cam.fieldOfView = 62f;
            if (GameManager.I != null && GameManager.I.Player != null)
            {
                GameManager.I.Player.Avatar.anim.SetAiming(false);
                GameManager.I.Player.Avatar.anim.SetMove(0f, true);
                if (GameManager.I.Player.Combat != null) GameManager.I.Player.Combat.SetVisible(true);
            }
        }

        public void ResetEffects()
        {
            if (CameraRig.Instance != null) CameraRig.Instance.Shake(0f);
            if (UI != null) UI.HideDialogue();
        }

        IEnumerator IntroRoutine()
        {
            Playing = true;
            skip = false;
            GameManager g = GameManager.I;
            if (g == null || g.Player == null) { Finish(); yield break; }
            g.InCutscene = true;
            g.SetPhase(GamePhase.Cutscene);
            if (g.Hud != null) g.Hud.Hide();
            if (UI != null)
            {
                UI.Show();
                UI.SetLetterbox(true, true);
                UI.SetSubtitle("");
                yield return UI.FadeTo(1f, 0f);
            }
            if (rig != null) rig.SetCinematic(true);
            if (g.Player.Combat != null) g.Player.Combat.SetVisible(false);
            g.Player.Avatar.anim.SetMove(0f, true);
            g.Player.Avatar.anim.SetTalking(false);
            Transform playerHead = g.Player.Avatar.head;
            Vector3 pp = g.Player.transform.position;

            if (UI != null) yield return UI.FadeTo(0f, 1.2f);
            if (UI != null) yield return UI.TitleCard("WeeK VII", "O  P  E  N      W  O  R  L  D", 3.2f);
            if (skip) { Finish(); yield break; }

            // --- Aerial establishing shot over the bay -------------------------
            if (UI != null) UI.SetSubtitle("Los Angeles. Güneş batarken şehir uyanır; borçlar ise asla uyumaz.");
            yield return MoveCam(new Vector3(430f, 150f, 520f), new Vector3(250f, 96f, 320f), new Vector3(0f, 12f, 0f), 6.5f, 55f);
            if (skip) { Finish(); yield break; }

            // --- Beach: Leo gets the call --------------------------------------
            g.Player.transform.rotation = Quaternion.Euler(0f, 178f, 0f);
            Vector3 beachCam = pp + new Vector3(3.1f, 2.25f, -4.2f);
            yield return MoveCam(beachCam, beachCam + new Vector3(0.5f, 0.1f, -0.7f), playerHead.position + Vector3.up * 0.15f, 3.0f, 42f);
            if (UI != null) UI.SetSubtitle("");
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.8f);
            g.Player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Talk, 3.2f);
            yield return Say("VEGA", "Leo. Sonunda geldin. Bu şehir seni bekliyordu... ama sabrı kısa.", UITheme.Pink, 2.8f);
            yield return Say("LEO", "Beni buraya para için çağırdın, Vega. Hikâye dinlemek için değil.", UITheme.White, 2.6f);
            yield return Say("VEGA", "Para, sadakat ister. Ocean Avenue'da bir dostun seni bekliyor. Ona güven, ama sırtını dönme.", UITheme.Pink, 3.2f);
            if (skip) { Finish(); yield break; }

            // --- Club exterior: Marco -----------------------------------------
            Vector3 club = pp + new Vector3(17f, 0f, 21f);
            CharacterRig marco = SpawnActor("Marco", club + new Vector3(9f, 0f, 7f), new Color(0.13f, 0.15f, 0.19f), new Color(0.9f, 0.87f, 0.8f), false, true);
            CharacterRig ana = SpawnActor("Ana", club + new Vector3(13f, 0f, 9f), new Color(0.9f, 0.2f, 0.48f), new Color(0.08f, 0.09f, 0.12f), true, false);
            marco.transform.rotation = Quaternion.Euler(0f, 205f, 0f);
            ana.transform.rotation = Quaternion.Euler(0f, 220f, 0f);

            Vector3 clubCam = club + new Vector3(-7f, 3.4f, -10f);
            yield return MoveCam(clubCam, clubCam + new Vector3(2f, 0.4f, 1.5f), marco.transform.position + Vector3.up * 1.4f, 3.0f, 46f);
            if (UI != null) UI.SetSubtitle("Ocean Avenue · 23:48");
            yield return WalkTo(marco, club + new Vector3(1.4f, 0f, 0.6f), 1.8f);
            marco.anim.PlayGesture(CharacterAnimator.Gesture.Wave, 1.6f);
            yield return Say("MARCO", "Leo Reyes! Efsane geri döndü. Şehir değişti dostum; artık kimin kime borçlu olduğu önemli.", UITheme.Cyan, 2.8f);
            yield return Say("LEO", "Ben sadece işimi yapıp borcumu kapatmak istiyorum.", UITheme.White, 2.4f);
            marco.anim.PlayGesture(CharacterAnimator.Gesture.Shrug, 1.8f);
            yield return Say("MARCO", "Borç mu? Bu şehirde borç, ölümden sonra da devam eder. Ama önce bir iş var.", UITheme.Cyan, 3.0f);
            yield return Say("ANA", "Vega'nın adamları limanda mal indiriyor. Bizim payımızı almadan önce orada olmalıyız.", UITheme.Amber, 3.0f);
            if (skip) { Finish(); yield break; }

            // --- Ambush --------------------------------------------------------
            Vector3 carPos = club + new Vector3(24f, 0.15f, 18f);
            Vehicle car = VehicleFactory.Spawn("sedan", carPos, 245f, true, false);
            if (car != null) props.Add(car.gameObject);
            CharacterRig goon1 = SpawnActor("Goon1", carPos + new Vector3(-2.2f, 0f, -2.5f), new Color(0.08f, 0.09f, 0.11f), new Color(0.05f, 0.05f, 0.06f), false, true);
            CharacterRig goon2 = SpawnActor("Goon2", carPos + new Vector3(2.4f, 0f, -2.1f), new Color(0.2f, 0.06f, 0.08f), new Color(0.05f, 0.05f, 0.06f), false, true);
            CharacterRig goon3 = SpawnActor("Goon3", carPos + new Vector3(0.2f, 0f, -5f), new Color(0.06f, 0.12f, 0.1f), new Color(0.05f, 0.05f, 0.06f), false, true);
            goon1.transform.LookAt(marco.transform.position);
            goon2.transform.LookAt(marco.transform.position);
            goon3.transform.LookAt(marco.transform.position);
            goon1.anim.SetAiming(true);
            goon2.anim.SetAiming(true);
            goon3.anim.SetAiming(true);
            goon1.anim.PlayGesture(CharacterAnimator.Gesture.Aim, 3f);
            goon2.anim.PlayGesture(CharacterAnimator.Gesture.Aim, 3f);
            goon3.anim.PlayGesture(CharacterAnimator.Gesture.Aim, 3f);

            Vector3 ambushCam = club + new Vector3(6f, 2.8f, -8f);
            yield return MoveCam(ambushCam, ambushCam + new Vector3(-1.5f, 0.2f, 1f), carPos + Vector3.up * 1.2f, 2.4f, 52f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Siren, 0.5f);
            Shake(0.4f);
            yield return Say("???", "Marco. Patron seninle konuşmak istiyor. Silahları bırakın.", UITheme.Bad, 2.8f);
            marco.anim.PlayGesture(CharacterAnimator.Gesture.Lean, 2f);
            yield return Say("MARCO", "Leo... bu geceyi hatırla. Çünkü Los Angeles'ta ilk dersini almak üzeresin.", UITheme.Cyan, 3.2f);
            g.Player.Avatar.anim.SetAiming(true);
            g.Player.Avatar.anim.PlayGesture(CharacterAnimator.Gesture.Aim, 3f);
            if (g.Player.Combat != null) g.Player.Combat.SetVisible(true);
            yield return Say("LEO", "O zaman ders başlasın.", UITheme.White, 2.2f);
            if (UI != null) yield return UI.Flash(0.4f);
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.GunPistol, 0.9f);
            Shake(0.8f);
            if (skip) { Finish(); yield break; }

            // --- Title / handoff ----------------------------------------------
            if (UI != null) yield return UI.FadeTo(1f, 0.8f);
            if (UI != null) yield return UI.TitleCard("WeeK VII", "BÖLÜM I  ·  YENİ BİR HAYAT", 2.8f);
            if (UI != null) yield return UI.FadeTo(0f, 0.8f);
            if (UI != null) UI.HideDialogue();
            if (!skip) yield return new WaitForSeconds(0.3f);
            Finish();
        }

        IEnumerator DialogueRoutine(List<DialogueLine> lines, Action onDone)
        {
            Playing = true;
            skip = false;
            GameManager g = GameManager.I;
            if (g != null)
            {
                g.InCutscene = true;
                g.SetPhase(GamePhase.Cutscene);
                if (g.Hud != null) g.Hud.Hide();
            }
            if (UI != null)
            {
                UI.Show();
                UI.SetLetterbox(true, true);
                UI.SetSubtitle("");
            }
            if (rig != null) rig.SetCinematic(true);
            if (cam != null && g != null && g.Player != null)
            {
                Vector3 head = g.Player.Avatar.head.position;
                Vector3 p = head + new Vector3(2.1f, 0.5f, -3.1f);
                yield return MoveCam(cam.transform.position, p, head, 1.2f, 46f);
            }
            if (lines != null)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    if (skip) break;
                    DialogueLine l = lines[i];
                    yield return Say(GameData.Named(l.speaker), GameData.Named(l.text), SpeakerColor(l.speaker), Mathf.Max(1.4f, l.hold));
                }
            }
            if (UI != null) { UI.FadeTo(0f, 0.25f); UI.HideDialogue(); UI.SetLetterbox(false, true); UI.Hide(); }
            if (rig != null) rig.SetCinematic(false);
            Playing = false;
            if (g != null)
            {
                g.InCutscene = false;
                g.SetPhase(GamePhase.Playing);
                if (g.Hud != null) g.Hud.Show();
                g.UpdateCursor();
            }
            if (onDone != null) onDone();
        }

        IEnumerator Say(string who, string text, Color color, float hold)
        {
            if (UI == null) { yield return new WaitForSeconds(hold); yield break; }
            yield return UI.Say(who, text, color, hold);
        }

        IEnumerator MoveCam(Vector3 from, Vector3 to, Vector3 look, float duration, float fov)
        {
            if (cam == null) { yield return null; yield break; }
            cam.fieldOfView = fov;
            float t = 0f;
            while (t < duration)
            {
                if (skip) break;
                t += Time.deltaTime;
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                cam.transform.position = Vector3.Lerp(from, to, e);
                Vector3 target = look + new Vector3(Mathf.Sin(t * 0.4f) * 0.15f, 0f, 0f);
                cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position, Vector3.up);
                yield return null;
            }
        }

        IEnumerator WalkTo(CharacterRig actor, Vector3 target, float speed)
        {
            if (actor == null) yield break;
            actor.anim.SetMove(speed, true);
            float guard = 0f;
            while (Vector3.Distance(actor.transform.position, target) > 0.15f && guard < 8f)
            {
                if (skip) break;
                guard += Time.deltaTime;
                Vector3 dir = target - actor.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    actor.transform.position += dir.normalized * speed * Time.deltaTime;
                    actor.transform.rotation = Quaternion.Slerp(actor.transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 6f);
                }
                yield return null;
            }
            actor.anim.SetMove(0f, true);
        }

        CharacterRig SpawnActor(string name, Vector3 pos, Color shirt, Color pants, bool female, bool jacket)
        {
            CharacterStyle style = new CharacterStyle();
            style.shirt = shirt;
            style.pants = pants;
            style.female = female;
            style.jacket = jacket;
            style.jacketColor = shirt * 0.8f;
            style.skin = new Color(0.72f, 0.54f, 0.4f);
            style.hair = new Color(0.05f, 0.04f, 0.04f);
            style.sunglasses = true;
            CharacterRig r = CharacterBuilder.Build(null, style, false, name);
            r.transform.position = pos;
            actors.Add(r);
            return r;
        }

        Color SpeakerColor(string who)
        {
            if (string.IsNullOrEmpty(who)) return UITheme.White;
            string w = who.ToUpperInvariant();
            if (w.Contains("VEGA")) return UITheme.Pink;
            if (w.Contains("MARCO") || w.Contains("TEO") || w.Contains("NİA")) return UITheme.Cyan;
            if (w.Contains("MİRA")) return UITheme.Amber;
            if (w.Contains("SALGADO") || w.Contains("RICO")) return UITheme.Bad;
            if (w.Contains("ANA")) return UITheme.Amber;
            if (w.Contains("?")) return UITheme.Bad;
            return UITheme.White;
        }

        void Finish()
        {
            for (int i = 0; i < actors.Count; i++) if (actors[i] != null) Destroy(actors[i].gameObject);
            actors.Clear();
            for (int i = 0; i < props.Count; i++) if (props[i] != null) Destroy(props[i]);
            props.Clear();
            if (UI != null) { UI.HideDialogue(); UI.SetLetterbox(false, true); UI.Hide(); }
            if (rig != null) rig.SetCinematic(false);
            if (cam != null) cam.fieldOfView = 62f;
            if (GameManager.I != null && GameManager.I.Player != null)
            {
                GameManager.I.Player.Avatar.anim.SetAiming(false);
                GameManager.I.Player.Avatar.anim.SetMove(0f, true);
            }
            Playing = false;
            if (GameManager.I != null) GameManager.I.OnIntroFinished();
            else if (UI != null) UI.FinishIntro();
            routine = null;
        }
    }
}
