using System;
using System.IO;
using System.Linq;
using CarMatch.Core;
using UnityEditor;
using UnityEngine;

namespace CarMatch.EditorTools {
    public sealed partial class LevelToolWindow : EditorWindow {
        const string Folder = "Assets/_Project/Resources/Levels";

        [SerializeField] LevelData _level = NewLevel(1);
        [SerializeField] string _path;
        [SerializeField] bool _dirty;
        string[] _files;
        string[] _fileNames;
        int _selectedFile;
        int _newId = 1;
        Vector2 _scroll;
        string _message;

        [MenuItem("Car Match/Level Tool")]
        static void OpenWindow() {
            LevelToolWindow window = GetWindow<LevelToolWindow>("Level Tool");
            window.minSize = new Vector2(460, 420);
        }

        static LevelData NewLevel(int id) => new LevelData {
            id = id,
            rows = new[] { "....", "....", "...." },
        };

        void OnEnable() {
            RefreshFiles();
        }

        void OnProjectChange() {
            RefreshFiles();
            Repaint();
        }

        void RefreshFiles() {
            string selected = _files != null && _selectedFile >= 0 && _selectedFile < _files.Length ? _files[_selectedFile] : _path;
            _files = Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "level_*.json").OrderBy(p => p, StringComparer.Ordinal).ToArray()
                : Array.Empty<string>();
            _fileNames = _files.Select(Path.GetFileName).ToArray();
            _selectedFile = Math.Max(0, Array.IndexOf(_files, selected));
        }

        void OnGUI() {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawFileControls();
            EditorGUILayout.LabelField($"Level {_level.id}" + (_dirty ? " (unsaved)" : ""), EditorStyles.boldLabel);
            bool valid = DrawBoard();
            DrawJobs(valid);
            if (GUILayout.Button("Save level")) {
                RunJob("Save level", Save);
            }
            if (!string.IsNullOrEmpty(_message)) {
                EditorGUILayout.HelpBox(_message, MessageType.Info);
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawFileControls() {
            using (new EditorGUILayout.HorizontalScope()) {
                using (new EditorGUI.DisabledScope(_files.Length == 0)) {
                    _selectedFile = EditorGUILayout.Popup(_selectedFile, _fileNames);
                    if (GUILayout.Button("Open") && CanReplace()) {
                        OpenFile(_files[_selectedFile]);
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope()) {
                _newId = EditorGUILayout.IntField("New level id", _newId);
                if (GUILayout.Button("New") && CanReplace()) {
                    Load(NewLevel(_newId), null, true);
                    _noTarget = true;
                }
            }
        }

        bool CanReplace() => !_dirty || EditorUtility.DisplayDialog("Unsaved level",
            "Discard the unsaved changes to this level?", "Discard", "Keep editing");

        void OpenFile(string path) {
            try {
                LevelData level = JsonUtility.FromJson<LevelData>(File.ReadAllText(path));
                if (level?.rows == null || level.rows.Any(row => row == null)
                    || level.garages?.Any(g => g == null) == true) {
                    throw new InvalidDataException("Missing rows or garage data.");
                }
                level.garages ??= Array.Empty<GarageData>();
                level.variants ??= Array.Empty<VariantData>();
                level.report ??= new ReportData();
                Load(level, path, false);
                _noTarget = true;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is ArgumentException) {
                _message = $"Could not open {Path.GetFileName(path)}. {e.Message}";
            }
        }

        void Load(LevelData level, string path, bool dirty) {
            _level = level;
            _path = path;
            _dirty = dirty;
            _check = null;
            _reviews.Clear();
            _generatedPass = false;
            _message = null;
            GUI.FocusControl(null);
        }

        void BoardChanged() {
            // Replays contain full rows and garage queues from the previous board.
            _level.variants = Array.Empty<VariantData>();
            _dirty = true;
            _check = null;
            _reviews.Clear();
            _generatedPass = false;
            _message = null;
        }

        void Save() {
            if (_level.Validate().Count > 0) {
                _message = "Fix the validation errors before saving.";
                return;
            }
            if (_noTarget) {
                AcceptanceReport proof = LevelAcceptance.Check(_level, Settings(), Cancelled);
                if (!proof.Passed) {
                    _message = string.Join("\n", proof.Reasons);
                    return;
                }
            }
            else if (!_generatedPass && _check?.Passed != true) {
                Check();
                if (_check?.Passed != true) {
                    _message = "Save requires a passing check for the selected target.";
                    return;
                }
            }

            bool newFile = string.IsNullOrEmpty(_path);
            string path = newFile ? Path.Combine(Folder, $"level_{_level.id:D3}.json") : _path;
            if (newFile && File.Exists(path) && !EditorUtility.DisplayDialog("Replace level file",
                $"Replace {Path.GetFileName(path)} with this level?", "Replace", "Cancel")) {
                return;
            }

            WriteLevel(path);
            _path = path;
            _dirty = false;
            AssetDatabase.Refresh();
            RefreshFiles();
            _selectedFile = Math.Max(0, Array.IndexOf(_files, path));
            _message = $"Saved {Path.GetFileName(path)}.";
        }

        void WriteLevel(string path) {
            // JsonUtility follows field declaration order but indents with four spaces. LevelCli uses two.
            string[] lines = JsonUtility.ToJson(_level, true).Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++) {
                string content = lines[i].TrimStart(' ');
                int indent = (lines[i].Length - content.Length) / 2;
                lines[i] = new string(' ', indent) + content;
            }

            Directory.CreateDirectory(Folder);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                // A failed write must leave the previous playable level intact.
                File.WriteAllText(temporary, string.Join("\n", lines) + "\n");
                if (File.Exists(path)) {
                    File.Replace(temporary, path, null);
                }
                else {
                    File.Move(temporary, path);
                }
            }
            finally {
                File.Delete(temporary);
            }
        }
    }
}
