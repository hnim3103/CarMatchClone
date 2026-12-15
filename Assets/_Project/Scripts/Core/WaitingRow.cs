using System.Collections.Generic;

namespace CarMatch.Core {
    // The 7 places below the tray (rule 6, + Slot). Cars here never match; tapping one sends it
    // back to the tray, and the rest close up to the left.
    public sealed class WaitingRow {
        readonly List<int> _cars = new List<int>();

        public int Size { get; }
        public IReadOnlyList<int> Cars => _cars;
        public int FreePlaces => Size - _cars.Count;

        public WaitingRow(int size) {
            Size = size;
        }

        public WaitingRow Clone() {
            var copy = new WaitingRow(Size);
            copy._cars.AddRange(_cars);
            return copy;
        }

        public void AddRange(IEnumerable<int> cars) => _cars.AddRange(cars);

        public int TakeAt(int index) {
            int car = _cars[index];
            _cars.RemoveAt(index);
            return car;
        }

        public bool Remove(int carId) => _cars.Remove(carId);
    }
}
