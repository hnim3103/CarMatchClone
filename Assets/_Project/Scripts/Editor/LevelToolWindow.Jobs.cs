using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEditor;
using UnityEngine;

namespace CarMatch.EditorTools {
    public sealed partial class LevelToolWindow {
        readonly GeneratorSettings _generator = new GeneratorSettings {
            Columns = 5,
            Rows = 6,
            Colours = 4,
            CarsPerGarage = 3,
            WallShare = .1,
            TargetD = -2.2,
            Seed = 1,
        };
        readonly AcceptanceSettings _settings = new AcceptanceSettings { MinCarefulWin = .95 };
        bool _noTarget = true;
        int _variantCount = 10;
        AcceptanceReport _check;
        readonly List<(string board, LevelReview review)> _reviews = new List<(string board, LevelReview review)>();
        bool _generatedPass;
        string _job;
        string _phase;
        float _progress;
        double _nextPoll;
        bool _cancelled;

        void DrawJobs(bool valid) {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Generator", EditorStyles.boldLabel);
            _generator.Colours = EditorGUILayout.IntSlider("Colours", _generator.Colours, 1, GameConstants.MaxColoursPerLevel);
            _generator.Columns = EditorGUILayout.IntSlider("Generator columns", _generator.Columns, 1, GameConstants.MaxColumns);
            _generator.Rows = EditorGUILayout.IntSlider("Generator rows", _generator.Rows, 1, GameConstants.MaxRows);
            _generator.Garages = EditorGUILayout.IntSlider("Garages", _generator.Garages, 0, _generator.Columns * _generator.Rows / 2);
            _generator.CarsPerGarage = Math.Max(0, EditorGUILayout.IntField("Cars per garage", _generator.CarsPerGarage));
            _generator.WallShare = EditorGUILayout.Slider("Wall share", (float)_generator.WallShare, 0, 1);

            EditorGUILayout.LabelField("Generation and check settings", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _generator.TargetD = EditorGUILayout.DoubleField("Target D", _generator.TargetD);
            _settings.MinCarefulWin = EditorGUILayout.DoubleField("Minimum careful win (0 to 1)", _settings.MinCarefulWin);
            _settings.MinCarefulWin = Math.Max(0, Math.Min(1, _settings.MinCarefulWin));
            _generator.Seed = EditorGUILayout.IntField("Seed", _generator.Seed);
            _settings.CarelessGames = Math.Max(1, EditorGUILayout.IntField("Careless games", _settings.CarelessGames));
            _settings.CarefulGames = Math.Max(1, EditorGUILayout.IntField("Careful games", _settings.CarefulGames));
            _noTarget = EditorGUILayout.Toggle("Check without a D target", _noTarget);
            if (EditorGUI.EndChangeCheck()) {
                _check = null;
                _reviews.Clear();
                _generatedPass = false;
                _message = null;
            }
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button("Generate") && CanReplace()) {
                    RunJob("Generate level", Generate);
                }
                if (GUILayout.Button("Check")) {
                    RunJob("Check level", Check);
                }
            }
            DrawReport();
            DrawReviews();
            EditorGUILayout.LabelField($"Replay variants ({_level.variants.Length} stored)", EditorStyles.boldLabel);
            _variantCount = Math.Max(0, EditorGUILayout.IntField("Count", _variantCount));
            using (new EditorGUI.DisabledScope(!valid)) {
                if (GUILayout.Button("Remake variants")) {
                    RunJob("Make variants", MakeVariants);
                }
            }
        }

        AcceptanceSettings Settings() {
            _settings.Seed = _generator.Seed;
            _settings.TargetCarelessWin = _noTarget ? null : LevelGenerator.WinRateForD(_generator.TargetD);
            return _settings;
        }

        void RunJob(string title, Action action) {
            _job = title;
            _phase = title;
            _progress = 0;
            _nextPoll = 0;
            _cancelled = false;
            _message = null;
            try {
                if (!Cancelled()) {
                    action();
                }
                if (_cancelled) {
                    _message = $"{title} cancelled.";
                }
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) {
                _message = e.Message;
            }
            finally {
                EditorUtility.ClearProgressBar();
            }
        }

        bool Cancelled() {
            // Redrawing a native dialog for every simulated game slows down seeded generation.
            double now = EditorApplication.timeSinceStartup;
            if (!_cancelled && now >= _nextPoll) {
                _cancelled = EditorUtility.DisplayCancelableProgressBar(_job, _phase, _progress);
                _nextPoll = now + .1;
            }
            return _cancelled;
        }

        void Generate() {
            LevelData level = LevelGenerator.Generate(_generator, Settings(), Cancelled, attempt => {
                _phase = $"Attempt {attempt} of {_generator.MaxAttempts}";
                _progress = (float)(attempt - 1) / _generator.MaxAttempts;
                Cancelled();
            });
            if (level == null) {
                _message = "No level passed with these generator settings.";
                return;
            }
            level.id = _level.id;
            Load(level, _path, true);
            _generatedPass = true;
            _noTarget = false;
            _message = "Generated level passed.";
            Review();
        }

        void Check() {
            _generatedPass = false;
            _reviews.Clear();
            long polls = 0;
            _phase = "Validating and solving";
            _check = LevelAcceptance.Check(_level, Settings(), () => {
                // Core polls before validation, around the solver, then once per game and at each batch end.
                long game = polls++ - 3;
                if (!_noTarget && game >= 0) {
                    _phase = game <= _settings.CarelessGames ? "Measuring careless wins" : "Measuring careful wins";
                    _progress = Mathf.Clamp01((float)game / ((long)_settings.CarelessGames + _settings.CarefulGames + 1));
                }
                return Cancelled();
            });
            if (_check.Passed && _noTarget) {
                // Core skips simulations without a target. An explicit Check still needs measurements.
                _check.Careless = MeasureWithoutTarget(false);
                _check.Careful = MeasureWithoutTarget(true);
                if (_cancelled) {
                    _check.Reasons.Add("Level check was cancelled.");
                }
                else if (_check.Careful.WinRate < _settings.MinCarefulWin) {
                    _check.Reasons.Add($"Careful win rate {_check.Careful.WinRate:P2} is below the minimum {_settings.MinCarefulWin:P2}.");
                }
                _check.Passed = _check.Reasons.Count == 0;
            }
            if (_check.Passed) {
                _level.report = LevelAcceptance.ToReport(_level, _check);
                _dirty = true;
                Review();
            }
        }

        // Advice only: it never changes whether the level passed.
        void Review() {
            _reviews.Clear();
            try {
                for (int i = -1; i < _level.variants.Length; i++) {
                    _phase = "Reviewing choices and colour groups";
                    _progress = (i + 1f) / (_level.variants.Length + 1);
                    LevelData board = i < 0 ? _level : _level.WithVariant(i);
                    _reviews.Add((i < 0 ? "Level" : $"Variant {i + 1}", LevelReview.Measure(board, _settings.Seed, cancelled: Cancelled)));
                }
            }
            catch (OperationCanceledException) {
                // Boards already reviewed stay on screen.
            }
        }

        void DrawReviews() {
            foreach ((string board, LevelReview review) in _reviews) {
                EditorGUILayout.LabelField($"{board}: {review.Forced} of {review.Decisions} choices had one safe car, "
                    + $"{review.SamePairs} same-colour neighbours ({review.ShuffledPairs:F1} by chance)");
                foreach (string warning in review.Warnings()) {
                    EditorGUILayout.HelpBox($"{board}: {warning}", MessageType.Warning);
                }
            }
        }

        Measurement MeasureWithoutTarget(bool careful) {
            int games = careful ? _settings.CarefulGames : _settings.CarelessGames;
            _phase = careful ? "Measuring careful wins" : "Measuring careless wins";
            var random = new System.Random(_settings.Seed);
            int wins = 0;
            for (int i = 0; i < games; i++) {
                _progress = (float)i / games;
                if (Cancelled()) {
                    return default;
                }
                bool won = careful ? Difficulty.PlayCareful(_level, random) : Difficulty.PlayCareless(new GameState(_level), random);
                if (won) {
                    wins++;
                }
            }
            return new Measurement(wins, games - wins);
        }

        void DrawReport() {
            if (LevelAcceptance.IsReportOutOfDate(_level)) {
                EditorGUILayout.HelpBox("Report out of date.", MessageType.Warning);
            }
            else {
                ReportData report = _level.report;
                EditorGUILayout.LabelField($"Report: careless {report.carelessWin:P2}, careful {report.carefulWin:P2}, D {report.d:F3}");
            }
            if (_check == null) {
                return;
            }
            EditorGUILayout.LabelField(_check.Passed ? "Check passed" : "Check failed", EditorStyles.boldLabel);
            bool valid = _check.DataErrors.Count == 0;
            EditorGUILayout.LabelField(valid ? "Data: pass" : "Data: fail");
            EditorGUILayout.LabelField(!valid ? "Solver: skipped" : _check.Solver == SolveResult.Solvable
                ? "Solver: pass" : $"Solver: {_check.Solver} (no solution proven)");
            if (_check.Careless.Wins + _check.Careless.Losses > 0) {
                Measurement careless = _check.Careless;
                bool failed = _check.Reasons.Exists(r => r.StartsWith("Careless win rate", StringComparison.Ordinal));
                string result = failed ? "fail" : "pass";
                if (_noTarget) {
                    result = "no target";
                }
                EditorGUILayout.LabelField($"Careless: {result} ({careless.WinRate:P2}, D {careless.D:F3})");
            }
            else {
                EditorGUILayout.LabelField("Careless: unmeasured");
            }
            if (_check.Careful.Wins + _check.Careful.Losses > 0) {
                double rate = _check.Careful.WinRate;
                EditorGUILayout.LabelField($"Careful: {(rate >= _settings.MinCarefulWin ? "pass" : "fail")} ({rate:P2})");
            }
            else {
                EditorGUILayout.LabelField("Careful: unmeasured");
            }
            foreach (string reason in _check.Reasons) {
                EditorGUILayout.HelpBox(reason, MessageType.Warning);
            }
            EditorGUILayout.LabelField("Playtest: manual");
        }

        void MakeVariants() {
            VariantData[] variants = LevelVariant.MakeVariants(_level, _variantCount, Settings(), new System.Random(_generator.Seed), Cancelled);
            if (!_cancelled) {
                _level.variants = variants;
                _dirty = true;
                _message = $"Stored {variants.Length} of {_variantCount} requested variants.";
                Review();
            }
        }
    }
}
