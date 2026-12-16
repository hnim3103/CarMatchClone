using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game {
    public enum Sfx { TapGo, Park, Blocked, Merge, TrayWarn, GarageOut, Undo, Shuffle, AddSlot, Magnet, Nope, Button, Win, Lose }

    // Plays the one-shots in Resources/Audio/Sfx, named <id>_<take>.ogg (08_SFX_PLAN.md).
    // A fixed pool of voices: fast taps reuse the oldest one instead of piling up sources.
    public sealed class SfxPlayer : MonoBehaviour {
        const string MuteKey = "carmatch.sound.v1";
        const int Voices = 8;
        static readonly string[] Files = {
            "tap_go", "park", "blocked", "merge", "tray_warn", "garage_out", "undo",
            "shuffle", "add_slot", "magnet", "nope", "button", "win", "lose",
        };
        // Frequent sounds sit lower so the rare rewards stand out.
        static readonly float[] Volumes = { 0.55f, 0.45f, 0.8f, 0.9f, 0.7f, 0.7f, 0.8f, 0.8f, 0.8f, 0.8f, 0.7f, 0.5f, 0.9f, 0.9f };

        readonly List<AudioClip>[] _clips = new List<AudioClip>[Files.Length];
        AudioSource[] _voices;
        int _next;
        GameState _state;
        int _lastTrayCount;

        public bool Muted { get; private set; }

        void Awake() {
            for (int i = 0; i < _clips.Length; i++) {
                _clips[i] = new List<AudioClip>();
            }
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Audio/Sfx")) {
                int cut = clip.name.LastIndexOf('_');
                int id = cut > 0 ? Array.IndexOf(Files, clip.name.Substring(0, cut)) : -1;
                if (id >= 0) {
                    _clips[id].Add(clip);
                }
            }

            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
            }

            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            AudioListener.volume = Muted ? 0 : 1;
        }

        public void ToggleMute() {
            Muted = !Muted;
            AudioListener.volume = Muted ? 0 : 1;
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void Play(Sfx id) {
            List<AudioClip> takes = _clips[(int)id];
            if (takes.Count == 0) {
                return;
            }
            AudioSource voice = _voices[_next];
            _next = (_next + 1) % Voices;
            voice.clip = takes[UnityEngine.Random.Range(0, takes.Count)];
            voice.volume = Volumes[(int)id];
            // Small pitch wobble so the sounds heard many times per level never repeat exactly.
            voice.pitch = id == Sfx.TapGo || id == Sfx.Park ? UnityEngine.Random.Range(0.95f, 1.05f) : 1f;
            voice.Play();
        }

        public void Attach(BoardView view) {
            view.CarArrived += OnCarArrived;
            view.TriplePopped += () => Play(Sfx.Merge);
        }

        // Called for each new level; the old state's events are released.
        public void Watch(GameState state) {
            if (_state != null) {
                _state.CarLeftGrid -= OnCarLeftGrid;
                _state.CarBlocked -= OnCarBlocked;
                _state.CarLeftGarage -= OnCarLeftGarage;
            }
            _state = state;
            _lastTrayCount = 0;
            _state.CarLeftGrid += OnCarLeftGrid;
            _state.CarBlocked += OnCarBlocked;
            _state.CarLeftGarage += OnCarLeftGarage;
        }

        void Update() {
            // The warning plays once each time the tray reaches one free slot, matching the blink.
            if (_state == null) {
                return;
            }
            int count = _state.Tray.Cars.Count;
            if (count == _state.Tray.Size - 1 && _lastTrayCount < count) {
                Play(Sfx.TrayWarn);
            }
            _lastTrayCount = count;
        }

        void OnCarLeftGrid(int car, IReadOnlyList<(int x, int y)> road) => Play(Sfx.TapGo);
        void OnCarBlocked(int car) => Play(Sfx.Blocked);
        void OnCarLeftGarage(Garage garage, int car) => Play(Sfx.GarageOut);

        void OnCarArrived(int car) {
            if (_state != null && _state.Tray.Contains(car)) {
                Play(Sfx.Park);
            }
        }

        void OnDestroy() {
            if (_state != null) {
                _state.CarLeftGrid -= OnCarLeftGrid;
                _state.CarBlocked -= OnCarBlocked;
                _state.CarLeftGarage -= OnCarLeftGarage;
            }
        }
    }
}
