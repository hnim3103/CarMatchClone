using System;
using System.Collections.Generic;
using System.Linq;
using CarMatch.Core;
using UnityEditor;
using UnityEngine;

namespace CarMatch.EditorTools {
    public sealed partial class LevelToolWindow {
        const int CellSize = 30;
        static readonly string[] Directions = { "Up", "Down", "Left", "Right" };
        static readonly Color[] Tints = {
            new Color(1f, .45f, .4f), new Color(.4f, .65f, 1f), Color.yellow,
            new Color(.45f, .9f, .45f), new Color(.75f, .5f, 1f), new Color(1f, .65f, .25f),
            new Color(1f, .65f, .85f), Color.cyan, Color.white, new Color(.7f, .48f, .35f),
        };
        char _brush = LevelData.Road;
        int _direction = 1;
        Vector2Int _lastCell;

        bool DrawBoard() {
            int height = _level.rows.Length;
            int width = height == 0 ? 0 : _level.rows.Max(row => row.Length);
            EditorGUI.BeginChangeCheck();
            int columns = EditorGUILayout.DelayedIntField("Columns", width);
            int rows = EditorGUILayout.DelayedIntField("Rows", height);
            if (EditorGUI.EndChangeCheck()) {
                Resize(Mathf.Clamp(columns, 1, GameConstants.MaxColumns), Mathf.Clamp(rows, 1, GameConstants.MaxRows));
            }

            using (new EditorGUILayout.HorizontalScope()) {
                BrushButton(LevelData.Wall, "Wall #");
                BrushButton(LevelData.Road, "Road .");
                BrushButton(LevelData.Garage, "Garage G");
                _direction = EditorGUILayout.Popup(_direction, Directions);
            }
            for (int start = 0; start < Palette.Letters.Length; start += 5) {
                using (new EditorGUILayout.HorizontalScope()) {
                    foreach (char c in Palette.Letters.Skip(start).Take(5)) {
                        BrushButton(c, $"{c} {Palette.Names[c]}");
                    }
                }
            }
            DrawGrid();
            foreach (GarageData garage in _level.garages) {
                string cars = EditorGUILayout.TextField($"Cars ({garage.x},{garage.y}) {garage.dir}", garage.cars ?? "");
                if (cars != (garage.cars ?? "")) {
                    garage.cars = cars;
                    BoardChanged();
                }
            }
            List<string> errors = _level.Validate();
            foreach (string error in errors) {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }
            return errors.Count == 0;
        }

        void Resize(int width, int height) {
            string[] previous = _level.rows;
            _level.rows = Enumerable.Range(0, height).Select(y => {
                string row = y < previous.Length ? previous[y] : "";
                return row.Length > width ? row.Substring(0, width) : row.PadRight(width, LevelData.Road);
            }).ToArray();
            _level.garages = Array.FindAll(_level.garages, g => g.x >= 0 && g.x < width && g.y >= 0 && g.y < height);
            BoardChanged();
        }

        static Color Tint(char c) {
            int index = Palette.Letters.IndexOf(c);
            return index >= 0 ? Tints[index] : Color.white;
        }

        void BrushButton(char c, string label) {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = Tint(c);
            if (GUILayout.Toggle(_brush == c, label, GUI.skin.button)) {
                _brush = c;
            }
            GUI.backgroundColor = previous;
        }

        void DrawGrid() {
            int width = _level.rows.Length == 0 ? 0 : _level.rows.Max(row => row.Length);
            int columns = Math.Min(width, GameConstants.MaxColumns);
            int rows = Math.Min(_level.rows.Length, GameConstants.MaxRows);
            Rect grid = GUILayoutUtility.GetRect(columns * CellSize, rows * CellSize, GUILayout.ExpandWidth(false));
            int control = GUIUtility.GetControlID(FocusType.Passive);
            Event input = Event.current;
            if (input.type == EventType.Repaint) {
                Color previous = GUI.backgroundColor;
                for (int y = 0; y < rows; y++) {
                    for (int x = 0; x < Math.Min(columns, _level.rows[y].Length); x++) {
                        char c = _level.rows[y][x];
                        var cell = new Rect(grid.x + x * CellSize, grid.y + y * CellSize, CellSize, CellSize);
                        GUI.backgroundColor = Tint(c);
                        GUI.skin.button.Draw(cell, c.ToString(), false, false, false, false);
                    }
                }
                GUI.backgroundColor = previous;
            }

            if (input.button != 0) {
                return;
            }
            if (input.type == EventType.MouseDown && grid.Contains(input.mousePosition)) {
                GUIUtility.hotControl = control;
                GUI.FocusControl(null);
                _lastCell = CellAt(grid, input.mousePosition);
            }
            if (GUIUtility.hotControl != control) {
                return;
            }
            if (input.type == EventType.MouseUp) {
                GUIUtility.hotControl = 0;
                input.Use();
            }
            else if (input.type == EventType.MouseDown || input.type == EventType.MouseDrag) {
                if (grid.Contains(input.mousePosition)) {
                    Vector2Int cell = CellAt(grid, input.mousePosition);
                    int steps = Math.Max(1, Math.Max(Math.Abs(cell.x - _lastCell.x), Math.Abs(cell.y - _lastCell.y)));
                    for (int i = 1; i <= steps; i++) {
                        Vector2 point = Vector2.Lerp(_lastCell, cell, (float)i / steps);
                        Paint(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y));
                    }
                    _lastCell = cell;
                }
                input.Use();
                Repaint();
            }
        }

        static Vector2Int CellAt(Rect grid, Vector2 point) =>
            new Vector2Int((int)((point.x - grid.x) / CellSize), (int)((point.y - grid.y) / CellSize));

        void Paint(int x, int y) {
            if (x >= _level.rows[y].Length) {
                return;
            }
            GarageData garage = Array.Find(_level.garages, g => g.x == x && g.y == y);
            string direction = Directions[_direction];
            if (_level.rows[y][x] == _brush && (_brush == LevelData.Garage ? garage?.dir == direction : garage == null)) {
                return;
            }
            char[] row = _level.rows[y].ToCharArray();
            row[x] = _brush;
            _level.rows[y] = new string(row);
            if (_brush == LevelData.Garage) {
                if (garage == null) {
                    garage = new GarageData { x = x, y = y };
                    Array.Resize(ref _level.garages, _level.garages.Length + 1);
                    _level.garages[_level.garages.Length - 1] = garage;
                }
                garage.dir = direction;
            }
            else if (garage != null) {
                _level.garages = Array.FindAll(_level.garages, g => g.x != x || g.y != y);
            }
            BoardChanged();
        }
    }
}
