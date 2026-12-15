using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    // A garage on the grid (rule 5): cars come out of its door one at a time, in the order stored
    // in the level. The player sees only Count, never the colours.
    public sealed class Garage {
        readonly Queue<int> _cars = new Queue<int>();

        public int X { get; }
        public int Y { get; }
        public int FrontX { get; }
        public int FrontY { get; }
        public int Count => _cars.Count;
        public bool IsEmpty => _cars.Count == 0;

        public Garage(GarageData data, Func<char, int> newCar) {
            if (!data.TryGetFront(out int fx, out int fy)) {
                // LevelData.Validate rejects this; reaching here means an unchecked level was loaded.
                throw new ArgumentException($"Garage at ({data.x},{data.y}) has unknown dir '{data.dir}'.");
            }

            X = data.x;
            Y = data.y;
            FrontX = fx;
            FrontY = fy;
            foreach (char colour in data.cars ?? "") {
                _cars.Enqueue(newCar(colour));
            }
        }

        // The next car out of the door. Call only when !IsEmpty.
        public int TakeNext() => _cars.Dequeue();
    }
}
