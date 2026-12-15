using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    // Order matters: it is the tie-break order for a first-win reward (decision 20).
    public enum Booster { Undo, Shuffle, AddSlot, Magnet }

    // What is saved between visits (02_ARCHITECTURE.md section 4). Plain fields so the Game layer
    // can store it with JsonUtility; Core never touches PlayerPrefs.
    [Serializable]
    public class ProgressData {
        public int[] uses = NewUses();
        public int currentLevel = 1;
        public int[] wonLevels = Array.Empty<int>();
        public int lossStreak;
        public string lastColourSet = "";

        public static int[] NewUses() {
            int[] uses = new int[Enum.GetValues(typeof(Booster)).Length];
            for (int i = 0; i < uses.Length; i++) {
                uses[i] = GameConstants.StartingBoosterUses;
            }
            return uses;
        }

        // Saved data that does not make sense is treated as a new player (02_ARCHITECTURE.md section 4).
        public bool IsValid() {
            if (uses == null || uses.Length != Enum.GetValues(typeof(Booster)).Length || wonLevels == null) {
                return false;
            }

            foreach (int count in uses) {
                if (count < 0) {
                    return false;
                }
            }
            return currentLevel >= 1 && lossStreak >= 0;
        }
    }

    // Booster uses for the whole game and level progress (rule 7).
    public sealed class Progress {
        const int LossesForGift = 3;

        public ProgressData Data { get; private set; }

        public Progress(ProgressData saved = null) {
            Data = saved != null && saved.IsValid() ? saved : new ProgressData();
        }

        public int UsesLeft(Booster booster) => Data.uses[(int)booster];
        public bool HasWon(int levelId) => Array.IndexOf(Data.wonLevels, levelId) >= 0;

        // Call only after the booster really ran (GameState returned true): a shuffle that could not
        // help costs nothing (decision 10).
        public bool Spend(Booster booster) {
            if (Data.uses[(int)booster] == 0) {
                return false;
            }

            Data.uses[(int)booster]--;
            return true;
        }

        // Returns the button that got +1, or null. Only the first win of a level is rewarded (T3).
        public Booster? RecordWin(int levelId) {
            Data.lossStreak = 0;
            if (HasWon(levelId)) {
                return null;
            }

            var won = new List<int>(Data.wonLevels) { levelId };
            Data.wonLevels = won.ToArray();
            Booster fewest = Booster.Undo;
            foreach (Booster booster in Enum.GetValues(typeof(Booster))) {
                // Strictly fewer: on a tie the earlier button in the enum keeps it.
                if (UsesLeft(booster) < UsesLeft(fewest)) {
                    fewest = booster;
                }
            }

            Data.uses[(int)fewest]++;
            return fewest;
        }

        // Only a full tray is a loss; RETRY never calls this (decision 22). Returns the gifted button, or null.
        // The rule's "3 losses in a row WHILE every button is at 0" is read strictly: a loss with any use
        // left breaks the row (T4).
        public Booster? RecordLoss() {
            if (!AllEmpty()) {
                Data.lossStreak = 0;
                return null;
            }

            Data.lossStreak++;
            if (Data.lossStreak < LossesForGift) {
                return null;
            }

            Data.lossStreak = 0;
            Data.uses[(int)Booster.AddSlot]++; // decision 21
            return Booster.AddSlot;
        }

        // Moving to another level starts a new loss row: the rule counts losses on the same level.
        public void GoToLevel(int levelId) {
            if (levelId != Data.currentLevel) {
                Data.currentLevel = levelId;
                Data.lossStreak = 0;
            }
        }

        // "Start over": level 1, 3 uses of each button, nothing won (T8).
        public void StartOver() => Data = new ProgressData();

        bool AllEmpty() {
            foreach (int count in Data.uses) {
                if (count > 0) {
                    return false;
                }
            }
            return true;
        }
    }
}
