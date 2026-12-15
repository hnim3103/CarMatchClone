using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    // The 7-slot row under the grid (rule 3). Holds car ids, left to right.
    public sealed class Tray {
        readonly List<int> _cars = new List<int>();
        readonly Func<int, char> _colourOf;

        public int Size { get; }
        public IReadOnlyList<int> Cars => _cars;
        public bool IsFull => _cars.Count >= Size;

        public Tray(int size, Func<int, char> colourOf) {
            Size = size;
            _colourOf = colourOf;
        }

        // Directly right of the last car of its colour, or at the end if that colour is not here.
        // Returns the slot used, so the view knows where to drive the car.
        public int Add(int carId) {
            char colour = _colourOf(carId);
            int last = _cars.FindLastIndex(id => _colourOf(id) == colour);
            if (last >= 0) {
                _cars.Insert(last + 1, carId);
                return last + 1;
            }
            else {
                _cars.Add(carId);
                return _cars.Count - 1;
            }
        }

        // If `colour` now has GameConstants.MatchCount cars here, remove them and return their ids
        // (the rest close up to the left on their own). Otherwise return Array.Empty<int>(),
        // which allocates nothing: the solver will call this millions of times.
        public IReadOnlyList<int> ClearTriple(char colour) {
            int start = _cars.FindIndex(id => _colourOf(id) == colour);
            if (start < 0) {
                return Array.Empty<int>();
            }

            int count = 0;
            while (start + count < _cars.Count && _colourOf(_cars[start + count]) == colour) {
                count++;
            }

            if (count < GameConstants.MatchCount) {
                return Array.Empty<int>();
            }

            List<int> cleared = _cars.GetRange(start, count);
            _cars.RemoveRange(start, count);
            return cleared;
        }
    }
}
