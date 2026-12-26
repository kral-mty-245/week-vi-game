using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    public class CareerSystem : MonoBehaviour
    {
        public static CareerSystem I;
        public bool ShiftActive { get; private set; }
        public int ShiftServed { get; private set; }
        public int ShiftGoal = 5;
        public int LastShiftServed { get; private set; }
        public float ShiftTime { get; private set; }
        public float ShiftDuration = 90f;
        public CareerDef ShiftCareer { get { return currentShift; } }

        private readonly Dictionary<string, CareerProgress> progress = new Dictionary<string, CareerProgress>();
        private readonly HashSet<string> unlocked = new HashSet<string>();
        private CareerDef currentShift;

        void Awake() { I = this; }

        public void Initialize()
        {
            if (progress.Count == 0)
            {
                for (int i = 0; i < GameData.Careers.Count; i++) GetProgress(GameData.Careers[i].id);
            }
            unlocked.Add("cashier");
            unlocked.Add("mechanic");
            unlocked.Add("delivery");
        }

        public CareerProgress GetProgress(string id)
        {
            CareerProgress p;
            if (!progress.TryGetValue(id, out p))
            {
                p = new CareerProgress { id = id, level = 1 };
                progress[id] = p;
            }
            return p;
        }

        public bool CanWork(string id)
        {
            CareerDef def = GameData.Career(id);
            if (def == null) return false;
            if (unlocked.Contains(id)) return true;
            return GameManager.I != null && GameManager.I.Level >= def.requiredLevel;
        }

        public void Unlock(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (unlocked.Add(id) && GameManager.I != null)
                GameManager.I.Notify("Yeni kariyer açıldı: " + (GameData.Career(id) != null ? GameData.Career(id).name : id), UITheme.Good);
        }

        public bool StartShift(string id)
        {
            if (ShiftActive) return false;
            CareerDef def = GameData.Career(id);
            if (def == null || !CanWork(id)) { if (GameManager.I != null) GameManager.I.Notify("Bu kariyer için seviye atlamalısın.", UITheme.Bad); return false; }
            currentShift = def;
            ShiftActive = true;
            ShiftServed = 0;
            LastShiftServed = 0;
            ShiftTime = ShiftDuration;
            if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Phone, 0.4f);
            return true;
        }

        void Update()
        {
            if (!ShiftActive) return;
            if (GameManager.I == null || GameManager.I.Phase != GamePhase.Playing) return;
            ShiftTime -= Time.deltaTime;
            if (ShiftTime <= 0f) EndShift(false);
        }

        public void Serve(int actionIndex)
        {
            if (!ShiftActive || currentShift == null) return;
            CareerAction action = currentShift.actions[Mathf.Clamp(actionIndex, 0, currentShift.actions.Count - 1)];
            ShiftServed++;
            if (GameManager.I != null)
            {
                GameManager.I.AddMoney(action.money);
                GameManager.I.AddXp(action.xp);
            }
            CareerProgress p = GetProgress(currentShift.id);
            p.xp += action.xp;
            int need = 120 + (p.level - 1) * 90;
            while (p.xp >= need)
            {
                p.xp -= need;
                p.level = Mathf.Min(currentShift.maxLevel, p.level + 1);
                need = 120 + (p.level - 1) * 90;
                if (GameManager.I != null) GameManager.I.Notify(currentShift.name + " seviye " + p.level + "!", UITheme.Good);
            }
            p.totalEarned += action.money;
            LastShiftServed = ShiftServed;
            if (ShiftServed >= ShiftGoal) EndShift(true);
        }

        /// <summary>7.7: money earned in a job done out in the city: counts for the level of that career, a higher level pays more.</summary>
        public int Earn(string id, int cash, int xp)
        {
            CareerDef d = GameData.Career(id); if (d == null) return cash; CareerProgress p = GetProgress(id); cash = Mathf.RoundToInt(cash * (1f + (p.level - 1) * 0.04f) * (SlotPrefs.GetInt("phone.pro") == 1 ? 1.1f : 1f)); p.xp += xp; p.totalEarned += cash; int need = 120 + (p.level - 1) * 90;
            while (p.xp >= need && p.level < d.maxLevel) { p.xp -= need; p.level++; need = 120 + (p.level - 1) * 90; if (GameManager.I != null) GameManager.I.Notify(d.name + " seviye " + p.level + "!", UITheme.Good); } if (GameManager.I != null) GameManager.I.AddXp(xp); return cash;
        }

        public void EndShift(bool success)
        {
            if (!ShiftActive) return;
            ShiftActive = false;
            LastShiftServed = ShiftServed;
            if (currentShift == null) return;
            CareerProgress p = GetProgress(currentShift.id);
            p.shifts++;
            if (success)
            {
                int salary = currentShift.salary + Mathf.RoundToInt(p.level * 6f); if (SlotPrefs.GetInt("phone.pro") == 1) salary = Mathf.RoundToInt(salary * 1.1f);
                if (GameManager.I != null)
                {
                    GameManager.I.AddMoney(salary);
                    GameManager.I.AddXp(currentShift.xp + 20);
                    GameManager.I.Notify(currentShift.name + " vardiyası tamamlandı. Maaş: " + UIFactory.Money(salary), UITheme.Good);
                }
                if (AudioManager.I != null) AudioManager.I.PlaySfx2D(Sfx.Success, 0.6f);
            }
            else
            {
                if (GameManager.I != null) GameManager.I.Notify("Vardiya yarıda kaldı.", UITheme.Bad);
            }
        }

        public void AbortShift()
        {
            if (ShiftActive) EndShift(false);
        }

        public List<CareerProgress> CopyProgress()
        {
            List<CareerProgress> list = new List<CareerProgress>();
            foreach (var kv in progress)
                list.Add(new CareerProgress { id = kv.Value.id, level = kv.Value.level, xp = kv.Value.xp, shifts = kv.Value.shifts, totalEarned = kv.Value.totalEarned });
            return list;
        }

        public void Restore(List<CareerProgress> list)
        {
            progress.Clear();
            if (list != null)
                for (int i = 0; i < list.Count; i++) progress[list[i].id] = list[i];
            if (progress.Count == 0) Initialize();
        }
    }
}
