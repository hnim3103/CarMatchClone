using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    // A garage on the grid (rule 5): cars come out of its door one at a time, in the order stored
    // in the level. The player sees only Count, never the colours.
    public sealed class Garage {
        // A list, not a queue: Undo puts a car back at the front, and Magnet pulls from the middle.
        readonly List<int> _cars = new List<int>();

        public int X { get; }
        public int Y { get; }
        public int FrontX { get; }
        public int FrontY { get; }
        public int Count => _cars.Count;
        // For the solver only; the view must show Count, never these colours (rule 5).
        internal IReadOnlyList<int> Cars => _cars;
        internal void SetHiddenCar(int slot, int carId) => _cars[slot] = carId;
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
                _cars.Add(newCar(colour));
            }
        }

        Garage(Garage other) {
            X = other.X;
            Y = other.Y;
            FrontX = other.FrontX;
            FrontY = other.FrontY;
            _cars.AddRange(other._cars);
        }

        public Garage Clone() => new Garage(this);

        // The next car out of the door. Call only when !IsEmpty.
        public int TakeNext() {
            int car = _cars[0];
            _cars.RemoveAt(0);
            return car;
        }

        // Undo: the car that just came out goes back in, first in line again.
        public void PutBack(int carId) => _cars.Insert(0, carId);

        // Magnet: the first car of this colour still inside, or Board.NoCar.
        public int TakeFirstOf(char colour, Func<int, char> colourOf) {
            int index = _cars.FindIndex(id => colourOf(id) == colour);
            if (index < 0) {
                return Board.NoCar;
            }

            int car = _cars[index];
            _cars.RemoveAt(index);
            return car;
        }
    }
}
