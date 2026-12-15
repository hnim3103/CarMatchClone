using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public enum TapResult { Ignored, Blocked, Taken }

    // Runs the rules of one game by coordinating Board and Tray (02_ARCHITECTURE.md).
    // The view places each car by reading Board and Tray, and listens to the events only for
    // one-off moments a position change cannot show: shake, pop, win, loss.
    public sealed class GameState {
        readonly List<char> _colourById = new List<char>();

        public Board Board { get; }
        public Tray Tray { get; }
        public bool IsLost { get; private set; }

        public event Action<int> CarBlocked;                    // car id
        public event Action<int, int> CarTaken;                 // car id, tray slot
        public event Action<IReadOnlyList<int>> TripleCleared;  // car ids
        public event Action Won;
        public event Action Lost;

        public GameState(LevelData level) {
            Board = new Board(level.rows, NewCar);
            Tray = new Tray(level.traySize, ColourOf);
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

        // Won when no car is left on the board or in the tray (garages and waiting row come later).
        public bool IsWon => Board.IsEmpty && Tray.Cars.Count == 0;
    }
}
