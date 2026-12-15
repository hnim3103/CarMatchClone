using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public enum TapResult { Ignored, Blocked, Taken }

    // Runs the rules of one game by coordinating Board, Garages and Tray (02_ARCHITECTURE.md).
    // The view places each car by reading the state, and listens to the events only for
    // one-off moments a position change cannot show: shake, pop, garage door, win, loss.
    public sealed class GameState {
        readonly List<char> _colourById = new List<char>();
        readonly List<Garage> _garages = new List<Garage>();

        public Board Board { get; }
        public Tray Tray { get; }
        public IReadOnlyList<Garage> Garages => _garages;
        public bool IsLost { get; private set; }

        public event Action<int> CarBlocked;                    // car id
        public event Action<int, int> CarTaken;                 // car id, tray slot
        public event Action<IReadOnlyList<int>> TripleCleared;  // car ids
        public event Action Won;
        public event Action Lost;
        public event Action<Garage, int> CarLeftGarage;         // garage, car id now on its front cell

        public GameState(LevelData level) {
            // Board first, then garages in file order: ids stay the same for the same file.
            Board = new Board(level.rows, NewCar);
            foreach (GarageData data in level.garages ?? Array.Empty<GarageData>()) {
                _garages.Add(new Garage(data, NewCar));
            }

            Tray = new Tray(level.traySize, ColourOf);
            // L9: a garage with an empty front cell sends a car out at once. Nobody listens yet;
            // the view draws the starting state by reading it.
            ReleaseGarages();
        }

        int NewCar(char colour) {
            _colourById.Add(colour);
            return _colourById.Count - 1;
        }

        public char ColourOf(int carId) => _colourById[carId];

        public TapResult Tap(int x, int y) {
            if (IsLost || !Board.InBounds(x, y)) {
                return TapResult.Ignored;
            }

            int car = Board.CarAt(x, y);
            if (car == Board.NoCar) {
                return TapResult.Ignored;
            }

            if (!Board.CanLeave(x, y)) {
                CarBlocked?.Invoke(car);
                return TapResult.Blocked;
            }

            Board.RemoveCar(x, y);
            // Not inside Invoke(...): with no listener, ?. skips the arguments too and the car would vanish.
            int slot = Tray.Add(car);
            CarTaken?.Invoke(car, slot);
            ReleaseGarages();
            ResolveTray(ColourOf(car));
            return TapResult.Taken;
        }

        // Order matters (L6): a 7th car that completes a triple is cleared before the loss check.
        void ResolveTray(char colour) {
            IReadOnlyList<int> cleared = Tray.ClearTriple(colour);
            if (cleared.Count > 0) {
                TripleCleared?.Invoke(cleared);
            }

            if (Tray.IsFull) {
                IsLost = true;
                Lost?.Invoke();
            }
            else if (IsWon) {
                Won?.Invoke();
            }
        }

        // A garage whose front cell is empty sends out its next car (rule 5).
        void ReleaseGarages() {
            foreach (Garage garage in _garages) {
                if (!garage.IsEmpty && Board.CarAt(garage.FrontX, garage.FrontY) == Board.NoCar) {
                    int car = garage.TakeNext();
                    Board.PlaceCar(garage.FrontX, garage.FrontY, car);
                    CarLeftGarage?.Invoke(garage, car);
                }
            }
        }

        // Won when no car is left on the board, in the garages or in the tray (waiting row comes later).
        public bool IsWon => Board.IsEmpty && Tray.Cars.Count == 0 && _garages.TrueForAll(g => g.IsEmpty);
    }
}
