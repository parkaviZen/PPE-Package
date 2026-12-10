using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AluminiumPlant.Practice
{
    [Serializable]
    public class AdminUser
    {
        public string userId;
        public string userName;
        public string pinHash;      // sha256 hex of  "<userid lower case>|<pin>"
        public string agency;
        public string department;
    }

    [Serializable]
    public class AdminFile
    {
        public List<AdminUser> users = new List<AdminUser>();
    }

    /// <summary>Reads admin.json (the allowed users, written by the admin) and checks ID + PIN. The app never writes this file.</summary>
    public static class PracticeAuth
    {
        public const int MaxFailures = 3;
        public const int LockSeconds = 30;

        /// <summary>Where admin.json is read from (ships with the build in StreamingAssets).</summary>
        public static string AdminPath = Path.Combine(Application.streamingAssetsPath, "admin.json");
        public static string LoadError;

        static AdminFile file;
        static readonly Dictionary<string, int> failures = new Dictionary<string, int>();
        static readonly Dictionary<string, float> lockedUntil = new Dictionary<string, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { file = null; LoadError = null; failures.Clear(); lockedUntil.Clear(); AdminPath = Path.Combine(Application.streamingAssetsPath, "admin.json"); }

        public static string HashPin(string userId, string pin)
        {
            var bytes = Encoding.UTF8.GetBytes((userId ?? "").Trim().ToLowerInvariant() + "|" + (pin ?? ""));
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(bytes);
                var sb = new StringBuilder();
                foreach (var b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Loads and checks admin.json. A missing or broken file returns false (the app shows an error screen and stops).</summary>
        public static bool Load()
        {
            if (file != null) return true;
            LoadError = null;
            try
            {
                if (!File.Exists(AdminPath)) { LoadError = "admin.json was not found."; return false; }
                var f = JsonUtility.FromJson<AdminFile>(File.ReadAllText(AdminPath));
                if (f == null || f.users == null || f.users.Count == 0) { LoadError = "admin.json has no users."; return false; }
                foreach (var u in f.users)
                    if (string.IsNullOrWhiteSpace(u.userId) || string.IsNullOrWhiteSpace(u.pinHash)) { LoadError = "admin.json has a user without an ID or a PIN."; return false; }
                file = f;
                return true;
            }
            catch (Exception ex) { LoadError = "admin.json could not be read (" + ex.Message + ")."; return false; }
        }

        public static bool TryLogin(string userId, string pin, out AdminUser user, out string message)
        {
            user = null; message = null;
            string key = (userId ?? "").Trim().ToLowerInvariant();
            if (key.Length == 0 || string.IsNullOrEmpty(pin)) { message = "Enter your User ID and PIN."; return false; }
            if (!Load()) { message = LoadError; return false; }

            float until;
            if (lockedUntil.TryGetValue(key, out until))
            {
                float left = until - Time.realtimeSinceStartup;
                if (left > 0f) { message = "Too many wrong tries. Try again in " + Mathf.CeilToInt(left) + " s."; return false; }
                lockedUntil.Remove(key); failures[key] = 0;
            }

            string hash = HashPin(key, pin);
            foreach (var u in file.users)
            {
                if ((u.userId ?? "").Trim().ToLowerInvariant() == key && string.Equals(u.pinHash, hash, StringComparison.OrdinalIgnoreCase))
                {
                    failures[key] = 0; user = u; return true;
                }
            }
            // same message for an unknown user and a wrong PIN
            int n; failures.TryGetValue(key, out n); n++; failures[key] = n;
            if (n >= MaxFailures)
            {
                lockedUntil[key] = Time.realtimeSinceStartup + LockSeconds;
                message = "Too many wrong tries. Locked for " + LockSeconds + " s.";
            }
            else message = "Wrong User ID or PIN. (" + (MaxFailures - n) + " tries left)";
            return false;
        }
    }
}
