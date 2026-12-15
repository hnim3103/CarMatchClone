using System;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    // Saves Progress in PlayerPrefs. Call Save right after every change: the browser can close at any
    // moment (02_ARCHITECTURE.md section 4), and a spent use must stay spent after a reload (T2).
    public static class ProgressStore {
        const string Key = "carmatch.progress.v1";

        public static Progress Load() {
            try {
                string json = PlayerPrefs.GetString(Key, "");
                ProgressData data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ProgressData>(json);
                return new Progress(data); // missing or invalid data: a new player
            }
            catch (Exception e) {
                Debug.LogWarning($"Progress could not be read, starting fresh: {e.Message}");
                return new Progress();
            }
        }

        // T7: in a private window or with storage blocked the game stays playable; only progress is lost.
        public static void Save(Progress progress) {
            try {
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(progress.Data));
                PlayerPrefs.Save();
            }
            catch (Exception e) {
                Debug.LogWarning($"Progress could not be saved: {e.Message}");
            }
        }
    }
}
