using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace ViceCity.EditorTools
{
    /// <summary>
    /// Adds the invite-link intent filters to the game activity in the generated Gradle project:
    ///   weekvi://join/CODE                         (the site's "open the game" button)
    ///   https://week-vi.vercel.app/online/CODE     (App Link: opens the game directly when installed;
    ///                                                verified by site/.well-known/assetlinks.json)
    /// </summary>
    public class AndroidInviteLinks : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder { get { return 10; } }

        const string Filters =
            "            <intent-filter>\n" +
            "                <action android:name=\"android.intent.action.VIEW\" />\n" +
            "                <category android:name=\"android.intent.category.DEFAULT\" />\n" +
            "                <category android:name=\"android.intent.category.BROWSABLE\" />\n" +
            "                <data android:scheme=\"weekvi\" android:host=\"join\" />\n" +
            "            </intent-filter>\n" +
            "            <intent-filter android:autoVerify=\"true\">\n" +
            "                <action android:name=\"android.intent.action.VIEW\" />\n" +
            "                <category android:name=\"android.intent.category.DEFAULT\" />\n" +
            "                <category android:name=\"android.intent.category.BROWSABLE\" />\n" +
            "                <data android:scheme=\"https\" android:host=\"week-vi.vercel.app\" android:pathPrefix=\"/online/\" />\n" +
            "            </intent-filter>\n";

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) { Debug.LogWarning("[InviteLinks] manifest not found: " + manifest); return; }
            string xml = File.ReadAllText(manifest);
            if (xml.Contains("android:scheme=\"weekvi\"")) return;
            int main = xml.IndexOf("android.intent.action.MAIN");
            if (main < 0) { Debug.LogWarning("[InviteLinks] no launcher activity in " + manifest); return; }
            int end = xml.IndexOf("</intent-filter>", main);
            if (end < 0) return;
            end += "</intent-filter>".Length;
            xml = xml.Substring(0, end) + "\n" + Filters + xml.Substring(end);
            // a link must reach the running game, not start a second copy
            int act = xml.LastIndexOf("<activity", main);
            if (act >= 0 && !xml.Substring(act, main - act).Contains("launchMode"))
                xml = xml.Substring(0, act) + "<activity android:launchMode=\"singleTask\"" + xml.Substring(act + "<activity".Length);
            File.WriteAllText(manifest, xml);
            Debug.Log("[InviteLinks] intent filters added to " + manifest);
        }
    }
}
