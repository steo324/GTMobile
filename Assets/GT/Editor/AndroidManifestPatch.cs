using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace GT.EditorTools
{
    /// <summary>Traegt die Rechte fuer Updates und Mehrspieler ins Android-Manifest ein.</summary>
    public class AndroidManifestPatch : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            const string ns = "http://schemas.android.com/apk/res/android";
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(file);
            foreach (var perm in new[] { "android.permission.INTERNET", "android.permission.ACCESS_WIFI_STATE", "android.permission.CHANGE_WIFI_MULTICAST_STATE", "android.permission.REQUEST_INSTALL_PACKAGES" })
            {
                bool has = false;
                foreach (XmlElement e in doc.GetElementsByTagName("uses-permission")) has |= e.GetAttribute("name", ns) == perm;
                if (has) continue;
                var el = doc.CreateElement("uses-permission");
                el.SetAttribute("name", ns, perm);
                doc.DocumentElement.AppendChild(el);
            }
            doc.Save(file);
        }
    }
}
