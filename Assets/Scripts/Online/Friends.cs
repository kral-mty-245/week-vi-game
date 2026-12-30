using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ViceCity
{
    /// <summary>7.11: friends, blocked people and the messages with them. All of it stays on this device; people are known by their sign-in number, not by name.</summary>
    public static class Friends
    {
        [Serializable] public class Person { public string id, name; }
        [Serializable] public class Line { public string peer, text; public bool mine, seen; public long at; }
        [Serializable] class Book { public List<Person> friends = new List<Person>(), blocked = new List<Person>(); public List<Line> lines = new List<Line>(); }
        static Book book; const int PerPerson = 60;
        public static event Action Changed;

        static string FilePath
        {
            get { string q = ""; foreach (string a in Environment.GetCommandLineArgs()) if (a.StartsWith("-vcProfile=")) q = "_" + a.Substring(11); else if (a.StartsWith("-vc") && q == "") q = "_qa"; return Path.Combine(Application.persistentDataPath, "arkadaslar" + q + ".json"); }
        }
        static Book B
        {
            get
            {
                if (book != null) return book; try { if (File.Exists(FilePath)) book = JsonUtility.FromJson<Book>(File.ReadAllText(FilePath)); } catch (Exception e) { Debug.LogWarning("[Friends] " + e.Message); }
                if (book == null) book = new Book(); if (book.friends == null) book.friends = new List<Person>(); if (book.blocked == null) book.blocked = new List<Person>(); if (book.lines == null) book.lines = new List<Line>(); return book;
            }
        }
        static void Save() { try { File.WriteAllText(FilePath, JsonUtility.ToJson(B)); } catch (Exception e) { Debug.LogWarning("[Friends] " + e.Message); } if (Changed != null) Changed(); }

        public static List<Person> All { get { return B.friends; } }
        public static List<Person> Blocked { get { return B.blocked; } }
        static Person Find(List<Person> l, string id) { foreach (Person p in l) if (p.id == id) return p; return null; }
        public static bool Is(string id) { return Find(B.friends, id) != null; }
        public static bool IsBlocked(string id) { return !string.IsNullOrEmpty(id) && Find(B.blocked, id) != null; }
        public static string Short(string name) { return string.IsNullOrEmpty(name) ? "Oyuncu" : name.Split('#')[0]; }

        public static void Add(string id, string name) { if (string.IsNullOrEmpty(id) || Is(id)) return; Person b = Find(B.blocked, id); if (b != null) Block(id, name, false); B.friends.Add(new Person { id = id, name = name }); Save(); }
        public static void Remove(string id) { Person p = Find(B.friends, id); if (p == null) return; B.friends.Remove(p); Save(); }
        /// <summary>A blocked person's lines, invitations and voice do not come through any more.</summary>
        public static void Block(string id, string name, bool on)
        {
            if (string.IsNullOrEmpty(id)) return; Person p = Find(B.blocked, id); if (on == (p != null)) return;
            if (on) { B.blocked.Add(new Person { id = id, name = name }); Person f = Find(B.friends, id); if (f != null) B.friends.Remove(f); } else B.blocked.Remove(p);
            if (OnlineService.I != null) OnlineService.I.BlockVoice(id, on); Save();
        }
        /// <summary>People change their names.</summary>
        public static void Seen(string id, string name) { Person p = Find(B.friends, id); if (p != null && !string.IsNullOrEmpty(name) && p.name != name) { p.name = name; Save(); } }
        public static bool Online(string id) { if (OnlineService.I != null) foreach (OnlinePlayer p in OnlineService.I.Players) if (p.Id == id) return true; return false; }

        // ------------------------------------------------------------------ messages
        public static void Keep(ChatLine l)
        {
            if (l == null || !l.Private || string.IsNullOrEmpty(l.PeerId) || string.IsNullOrEmpty(l.Text) || l.Text.StartsWith("[")) return;
            B.lines.Add(new Line { peer = l.PeerId, text = l.Text, mine = l.Mine, seen = l.Mine, at = DateTime.UtcNow.Ticks }); int n = 0; for (int i = B.lines.Count - 1; i >= 0; i--) if (B.lines[i].peer == l.PeerId && ++n > PerPerson) B.lines.RemoveAt(i); if (!l.Mine) Seen(l.PeerId, l.PeerName); Save();
        }
        public static List<Line> With(string id) { return B.lines.FindAll(l => l.peer == id); }
        public static int Unread(string id) { int n = 0; foreach (Line l in B.lines) if (!l.seen && (id == null || l.peer == id)) n++; return n; }
        public static void Read(string id) { bool any = false; foreach (Line l in B.lines) if (l.peer == id && !l.seen) l.seen = any = true; if (any) Save(); }
    }
}
