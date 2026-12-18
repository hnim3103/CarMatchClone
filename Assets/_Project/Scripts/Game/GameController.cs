using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarMatch.Game {
    // Loads levels, turns taps and buttons into GameState calls, and records progress.
    // It never decides a rule (hard rule 3): GameState does, the view only draws it.
    public sealed class GameController : MonoBehaviour {
        // Rule 6: input is locked for about 0.5 s while a booster moves cars.
        const float BoosterLockSeconds = 0.5f;

        readonly List<LevelData> _levels = new List<LevelData>();
        readonly HashSet<int> _playedThisSession = new HashSet<int>();
        // Garage cars still driving to their cell: not tappable until parked (rule 5, L8).
        readonly HashSet<int> _parking = new HashSet<int>();
        readonly System.Random _random = new System.Random();

        Progress _progress;
        GameState _state;
        BoardView _view;
        Hud _hud;
        int _levelIndex;
        float _lockedUntil;
        // Win/loss is decided and saved at once, but shown only after the board's last animation ends.
        bool? _pendingWin;
        SfxPlayer _sfx;
        Booster? _pendingReward;

        void Start() {
#if UNITY_ANDROID
            // Android caps Unity at 30 fps by default, which makes the driving look rough.
            Application.targetFrameRate = 60;
#endif
            LoadLevelFiles();
            _progress = ProgressStore.Load();
            _view = gameObject.AddComponent<BoardView>();
            _view.CarArrived += car => _parking.Remove(car);
            _hud = gameObject.AddComponent<Hud>();
            _hud.BoosterPressed += UseBooster;
            _hud.RetryPressed += () => StartLevel(_levelIndex);
            _hud.NextPressed += () => StartLevel((_levelIndex + 1) % _levels.Count);
            _hud.StartOverPressed += StartOver;
            _sfx = gameObject.AddComponent<SfxPlayer>();
            _sfx.Attach(_view);
            _hud.ButtonClicked += () => _sfx.Play(Sfx.Button);
            _hud.MutePressed += () => {
                _sfx.ToggleMute();
                _hud.SetMuted(_sfx.Muted);
            };
            _hud.SetMuted(_sfx.Muted);

            if (_levels.Count == 0) {
                Debug.LogError("No valid level in Resources/Levels.");
                return;
            }

            int saved = _levels.FindIndex(l => l.id == _progress.Data.currentLevel);
            StartLevel(saved >= 0 ? saved : 0);
        }

        // M1: a broken file is reported and skipped; the other levels still play.
        void LoadLevelFiles() {
            foreach (TextAsset file in Resources.LoadAll<TextAsset>("Levels")) {
                try {
                    LevelData level = JsonUtility.FromJson<LevelData>(file.text);
                    List<string> errors = level.Validate();
                    if (errors.Count > 0) {
                        Debug.LogError($"Skipping {file.name}: {string.Join(" ", errors)}");
                        continue;
                    }

                    _levels.Add(level);
                }
                catch (Exception e) {
                    Debug.LogError($"Skipping {file.name}: {e.Message}");
                }
            }

            _levels.Sort((a, b) => a.id.CompareTo(b.id));
        }

        internal GameState State => _state;
        internal BoardView View => _view;
        internal int LevelCount => _levels.Count;
        internal int LevelId => _levels[_levelIndex].id;
        internal bool IsParking(int id) => _parking.Contains(id);

        internal void StartLevel(int index) {
            _levelIndex = index;
            LevelData file = _levels[index];
            // Rule 8: the first play uses the file's colours; every replay gets a checked variant and a new colour set.
            bool replay = !_playedThisSession.Add(file.id) || _progress.HasWon(file.id);
            LevelData level = replay ? LevelVariant.PickForReplay(file, _progress.Data.lastColourSet, _random) : file;

            _progress.GoToLevel(file.id);
            _progress.Data.lastColourSet = LevelVariant.ColourSetOf(level);
            ProgressStore.Save(_progress);

            _state = new GameState(level, _random.Next());
            _state.CarBlocked += OnBlocked;
            _state.CarLeftGarage += (garage, car) => _parking.Add(car);
            _state.Won += OnWon;
            _state.Lost += OnLost;
            _parking.Clear();
            _lockedUntil = 0;
            _pendingWin = null;

            _view.Show(_state);
            _sfx.Watch(_state);
            _hud.ShowLevel(file.id, _levels.Count);
            RefreshHud();
        }

        void Update() {
            if (_pendingWin.HasValue && !_view.IsBusy) {
                _hud.ShowResult(_pendingWin.Value, _pendingReward);
                _sfx.Play(_pendingWin.Value ? Sfx.Win : Sfx.Lose);
                _pendingWin = null;
            }

            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) {
                return;
            }

            // HUD first: its Retry/Next panel must work after a win or loss too.
            Vector2 screen = pointer.position.ReadValue();
            if (_hud.Press(screen)) {
                return;
            }

            if (_state == null || _state.IsLost || _state.IsWon || Time.time < _lockedUntil) {
                return;
            }

            if (_hud.Contains(screen)) {
                return; // the button handles it
            }

            if (_view.TryGetCell(screen, out int x, out int y)) {
                int car = _state.Board.CarAt(x, y);
                if (car != Board.NoCar && _parking.Contains(car)) {
                    return;
                }

                _state.Tap(x, y);
            }
            else if (_view.TryGetWaitingIndex(screen, out int index)) {
                _state.TapWaiting(index);
            }
            else {
                return;
            }

            AfterChange();
        }

        void UseBooster(Booster booster) {
            if (_state == null || _state.IsLost || _state.IsWon || Time.time < _lockedUntil
                || _progress.UsesLeft(booster) == 0) {
                return;
            }

            bool ran = booster switch {
                Booster.Undo => _state.Undo(),
                Booster.Shuffle => _state.Shuffle(),
                Booster.AddSlot => _state.AddSlot(),
                Booster.Magnet => _state.Magnet(),
                _ => false,
            };

            if (!ran) {
                _hud.Shake(booster); // decision 10: nothing changed, so no use is spent
                _sfx.Play(Sfx.Nope);
                return;
            }

            // Rule 7: saved the moment it is used, so a reload does not give it back (T2).
            _sfx.Play(booster switch {
                Booster.Undo => Sfx.Undo,
                Booster.Shuffle => Sfx.Shuffle,
                Booster.AddSlot => Sfx.AddSlot,
                _ => Sfx.Magnet,
            });
            _progress.Spend(booster);
            ProgressStore.Save(_progress);
            _lockedUntil = Time.time + BoosterLockSeconds;
            AfterChange();
        }

        void AfterChange() {
            _view.Sync();
            RefreshHud();
        }

        void RefreshHud() {
            _hud.SetBoosters(
                b => _progress.UsesLeft(b),
                b => b switch {
                    Booster.Undo => _state.CanUndo,
                    Booster.Shuffle => _state.CanShuffle,
                    Booster.AddSlot => _state.CanAddSlot,
                    Booster.Magnet => _state.CanMagnet,
                    _ => false,
                });
        }

        void OnBlocked(int car) {
            _view.Shake(car);
            Haptics.Light();
        }

        void OnWon() {
            Booster? reward = _progress.RecordWin(_levels[_levelIndex].id);
            ProgressStore.Save(_progress);
            (_pendingWin, _pendingReward) = (true, reward);
        }

        void OnLost() {
            _view.ShowLoss();
            Booster? gift = _progress.RecordLoss();
            ProgressStore.Save(_progress);
            (_pendingWin, _pendingReward) = (false, gift);
        }

        void StartOver() {
            _progress.StartOver();
            _playedThisSession.Clear();
            ProgressStore.Save(_progress);
            StartLevel(0);
        }
    }
}
