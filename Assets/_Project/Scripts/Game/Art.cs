using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game {
    public static class Art {
        public static readonly Color Wall = new Color32(48, 53, 66, 255);
        public static readonly Color Curb = new Color32(232, 222, 192, 255);
        public static readonly Color Garage = new Color32(63, 81, 104, 255);
        public static readonly Color Tray = new Color32(86, 122, 141, 255);

        public static readonly Color WallEdge = new Color32(91, 102, 115, 255);
        public static readonly Color Opening = new Color32(27, 33, 42, 255);
        public static readonly Color Count = new Color32(249, 248, 238, 255);
        public static readonly Color TrayRim = new Color32(132, 151, 161, 255);
        public static readonly Color Warning = Color.red;
        public static readonly Color KeyLight = new Color32(255, 241, 221, 255);
        public static readonly Color AmbientFill = new Color32(162, 162, 162, 255);

        static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();

        public static Color ColourOf(char letter) => letter switch {
            'A' => new Color32(232, 42, 48, 255),
            'B' => new Color32(45, 94, 231, 255),
            'C' => new Color32(255, 220, 39, 255),
            'D' => new Color32(49, 173, 73, 255),
            'E' => new Color32(134, 64, 192, 255),
            'F' => new Color32(252, 137, 27, 255),
            'H' => new Color32(255, 136, 193, 255),
            'I' => new Color32(38, 217, 222, 255),
            'J' => new Color32(249, 249, 244, 255),
            'K' => new Color32(130, 79, 43, 255),
            _ => throw new ArgumentOutOfRangeException(nameof(letter)),
        };

        public static Material Make(Color c) {
            if (!Materials.TryGetValue(c, out Material material) || material == null) {
                // The pipeline's defaultMaterial is null outside the Editor, so the paint is a shipped asset.
                material = new Material(Resources.Load<Material>("Visuals/CarPaint"));
                material.color = c;
                material.SetColor("_BaseColor", c);
                Materials[c] = material;
            }
            return material;
        }
    }
}
