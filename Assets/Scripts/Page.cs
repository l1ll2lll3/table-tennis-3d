using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace TableTennis
{
    /// <summary>Saves the trained player, and tells the page which extra keys a phone should offer.</summary>
    public static class Page
    {
        const string Key = "table-tennis-3d-career";
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void PageSave(string key, string text);
        [DllImport("__Internal")] static extern string PageLoad(string key);
        [DllImport("__Internal")] static extern void PageKeys(string label, string list);
        static void Write(string text) => PageSave(Key, text);
        static string Read() => PageLoad(Key);
        static void Offer(string label, string list) => PageKeys(label, list);
#else
        static void Write(string text) { PlayerPrefs.SetString(Key, text); PlayerPrefs.Save(); }
        static string Read() => PlayerPrefs.GetString(Key, "");
        static void Offer(string label, string list) { }
#endif
        static string offered;

        public static void Save(Career career) => Write(JsonUtility.ToJson(career.data));

        public static Career Load(Func<double> random)
        {
            try
            {
                string text = Read();
                var data = string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<CareerData>(text);
                if (data != null && data.Usable) return new Career(random, data);
            }
            catch (Exception e) { Debug.LogWarning("The saved player cannot be used: " + e.Message); }
            return new Career(random);
        }

        /// <summary>list: as in "KeyT=작전 시간|KeyR=맡기기". Empty hides the button.</summary>
        public static void Keys(string label, string list)
        {
            if (offered == list) return;
            offered = list;
            Offer(label, list);
        }
    }
}
