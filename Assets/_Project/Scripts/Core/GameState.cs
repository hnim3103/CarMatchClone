using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public enum TapResult { Ignored, Blocked, Taken }

    // Runs the rules of one game by coordinating Board, Garages, Tray and WaitingRow (02_ARCHITECTURE.md).
    // The view places each car by reading the state, and listens to the events only for
    // one-off moments a position change cannot show: shake, pop, garage door, win, loss.
    // Boosters live in GameState.Boosters.cs.
    public sealed partial class GameState {
        readonly List<char> _colourById;
        readonly List<Garage> _garages = new List<Garage>();
        readonly Random _random;

        // The grid car taken last, for Undo; null once Undo is no longer allowed.
        TakenFromGrid _lastTaken;

        public Board Board { get; }
        public Tray Tray { get; }
        public WaitingRow WaitingRow { get; }
        public IReadOnlyList<Garage> Garages => _garages;
        public bool IsLost { get; private set; }
        public int CarTotal => _colourById.Count;

        public event Action<int> CarBlocked;                    // car id
        public event Action<int, int> CarTaken;                 // car id, tray slot
        public event Action<int, IReadOnlyList<(int x, int y)>> CarLeftGrid; // car id, road from its cell to the bottom row
        public event Action<IReadOnlyList<int>> TripleCleared;  // car ids
        public event Action Won;
        public event Action Lost;
        public event Action<Garage, int> CarLeftGarage;         // garage, car id now on its front cell

        // The seed only drives Shuffle; everything else is fixed by the level file (decision 5).
        public GameState(LevelData level, int seed = 0) {
            _colourById = new List<char>();
            _random = new Random(seed);
            // Board first, then garages in file order: ids stay the same for the same file.
            Board = new Board(level.rows, NewCar);
            foreach (GarageData data in level.garages ?? Array.Empty<GarageData>()) {
                _garages.Add(new Garage(data, NewCar));
            }

            Tray = new Tray(level.traySize, ColourOf);
            WaitingRow = new WaitingRow(GameConstants.WaitingRowSize);
            // L9: a garage with an empty front cell sends a car out at once. Nobody listens yet;
            // the view draws the starting state by reading it.
            ReleaseGarages();
        }

        // Copy for the solver and the shuffle. Events and Undo history are not copied.
        GameState(GameState other) {
            _colourById = other._colourById; // never changes after construction
            _random = new Random(0);
            Board = other.Board.Clone();
            foreach (Garage garage in other._garages) {
                _garages.Add(garage.Clone());
            }

            Tray = other.Tray.Clone();
            WaitingRow = other.WaitingRow.Clone();
            IsLost = other.IsLost;
        }

        public GameState Clone() => new GameState(this);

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

            var road = new List<(int x, int y)>();
            if (!Board.TryFindExit(x, y, road)) {
                CarBlocked?.Invoke(car);
                return TapResult.Blocked;
            }

            Board.RemoveCar(x, y);
            CarLeftGrid?.Invoke(car, road);
            var record = new TakenFromGrid(car, x, y);
            // Not inside Invoke(...): with no listener, ?. skips the arguments too and the car would vanish.
            int slot = Tray.Add(car);
            CarTaken?.Invoke(car, slot);
            (record.Garage, record.GarageCar) = ReleaseGarages();
            _lastTaken = record;
            ResolveTray(ColourOf(car));
            return TapResult.Taken;
        }

        // A car in the waiting row goes back to the tray under the normal tray rules (rule 6).
        public TapResult TapWaiting(int index) {
            if (IsLost || index < 0 || index >= WaitingRow.Cars.Count) {
                return TapResult.Ignored;
            }

            int car = WaitingRow.TakeAt(index);
            int slot = Tray.Add(car);
            CarTaken?.Invoke(car, slot);
            _lastTaken = null; // rule 6: no Undo after a car came back from the waiting row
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
        // Returns the garage that released a car, if any, so Undo can put that car back.
        (Garage garage, int car) ReleaseGarages() {
            (Garage, int) released = (null, Board.NoCar);
            foreach (Garage garage in _garages) {
                if (!garage.IsEmpty && Board.CarAt(garage.FrontX, garage.FrontY) == Board.NoCar) {
                    int car = garage.TakeNext();
                    Board.PlaceCar(garage.FrontX, garage.FrontY, car);
                    CarLeftGarage?.Invoke(garage, car);
                    released = (garage, car);
                }
            }
            return released;
        }

        // Won when no car is left on the board, in the garages, in the waiting row or in the tray.
        public bool IsWon => Board.IsEmpty && Tray.Cars.Count == 0 && WaitingRow.Cars.Count == 0
            && _garages.TrueForAll(g => g.IsEmpty);

        sealed class TakenFromGrid {
            public readonly int Car, X, Y;
            public Garage Garage;  // the garage whose car took this cell, if any
            public int GarageCar = Board.NoCar;

            public TakenFromGrid(int car, int x, int y) {
                Car = car;
                X = x;
                Y = y;
            }
        }
    }
}
