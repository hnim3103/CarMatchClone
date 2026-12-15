using System.Collections.Generic;

namespace CarMatch.Core {
    // The four buttons (rule 6). Each Can* method is what the view uses to dim a button; each action
    // returns false and changes nothing when it cannot run, so no use is spent (uses come in V2).
    public sealed partial class GameState {
        // Shuffle tries this many arrangements, each checked by the solver with this state limit.
        // Small on purpose: it runs during play, also on a slow phone (hard rule 5).
        const int ShuffleAttempts = 24;
        const int ShuffleSolverLimit = 4000;

        // ---------- Undo ----------
        // Only the grid car taken last, only while it is still in the tray, and only if no booster
        // ran since and no car came back from the waiting row.
        public bool CanUndo => !IsLost && _lastTaken != null && Tray.Contains(_lastTaken.Car);

        public bool Undo() {
            if (!CanUndo) {
                return false;
            }

            TakenFromGrid record = _lastTaken;
            _lastTaken = null; // one step only (N4)
            Tray.Remove(record.Car);
            if (record.Garage != null && Board.CarAt(record.Garage.FrontX, record.Garage.FrontY) == record.GarageCar) {
                // N1: the garage car that took the cell goes back inside.
                Board.RemoveCar(record.Garage.FrontX, record.Garage.FrontY);
                record.Garage.PutBack(record.GarageCar);
            }

            Board.PlaceCar(record.X, record.Y, record.Car);
            return true;
        }

        // ---------- + Slot ----------
        public bool CanAddSlot => !IsLost && Tray.Cars.Count > 0 && WaitingRow.FreePlaces > 0;

        // Up to 3 cars from the right end of the tray; fewer if the waiting row has less room (N6).
        public bool AddSlot() {
            if (!CanAddSlot) {
                return false;
            }

            _lastTaken = null;
            WaitingRow.AddRange(Tray.TakeFromRight(System.Math.Min(GameConstants.MatchCount, WaitingRow.FreePlaces)));
            return true;
        }

        // ---------- Magnet ----------
        public bool CanMagnet => !IsLost && Tray.Cars.Count > 0;

        // Completes the triple of the rightmost tray car with just enough cars: from the grid first
        // (cars with a road out before blocked ones), then the waiting row, then garages (N8, N10).
        public bool Magnet() {
            if (!CanMagnet) {
                return false;
            }

            _lastTaken = null;
            char colour = ColourOf(Tray.Cars[Tray.Cars.Count - 1]);
            int needed = GameConstants.MatchCount - Tray.CountOf(colour);
            foreach (int car in FindForMagnet(colour, needed)) {
                // Not counted as a loss on the way (N9): the triple is resolved only after all cars arrive.
                int slot = Tray.Add(car);
                CarTaken?.Invoke(car, slot);
            }

            ReleaseGarages();
            ResolveTray(colour);
            return true;
        }

        // Removes and returns up to `needed` cars of `colour` in the magnet's order of preference.
        List<int> FindForMagnet(char colour, int needed) {
            var found = new List<int>();
            var gridOrder = new List<(int x, int y)>(Board.CarsWithRoadOut());
            foreach ((int x, int y) cell in Board.CarCells()) {
                if (!gridOrder.Contains(cell)) {
                    gridOrder.Add(cell);
                }
            }

            foreach ((int x, int y) in gridOrder) {
                if (found.Count < needed && ColourOf(Board.CarAt(x, y)) == colour) {
                    found.Add(Board.RemoveCar(x, y));
                }
            }

            for (int i = 0; i < WaitingRow.Cars.Count && found.Count < needed;) {
                if (ColourOf(WaitingRow.Cars[i]) == colour) {
                    found.Add(WaitingRow.TakeAt(i));
                }
                else {
                    i++;
                }
            }

            foreach (Garage garage in _garages) {
                while (found.Count < needed) {
                    int car = garage.TakeFirstOf(colour, ColourOf);
                    if (car == Board.NoCar) {
                        break;
                    }

                    found.Add(car);
                }
            }
            return found;
        }

        // ---------- Shuffle ----------
        public bool CanShuffle => !IsLost && Board.CarCount >= 2;

        // Swaps the grid cars among their cells. Keeps only an arrangement the solver proves winnable,
        // preferring one where a car that completes a triple has a road out. If none is found the board
        // stays as it is and false is returned, so no use is spent (decision 10, N11).
        public bool Shuffle() {
            if (!CanShuffle) {
                return false;
            }

            List<(int x, int y)> cells = Board.CarCells();
            var cars = new List<int>();
            foreach ((int x, int y) in cells) {
                cars.Add(Board.CarAt(x, y));
            }

            int[] best = null;
            for (int attempt = 0; attempt < ShuffleAttempts; attempt++) {
                int[] order = cars.ToArray();
                for (int i = order.Length - 1; i > 0; i--) {
                    int j = _random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }

                if (SameColours(order, cars)) {
                    continue; // nothing would change for the player
                }

                GameState trial = Clone();
                Arrange(trial.Board, cells, order);
                if (Solver.Solve(trial, ShuffleSolverLimit) != SolveResult.Solvable) {
                    continue;
                }

                best = order;
                if (trial.CanCompleteTripleNow()) {
                    break;
                }
            }

            if (best == null) {
                return false;
            }

            _lastTaken = null;
            Arrange(Board, cells, best);
            return true;
        }

        bool SameColours(int[] order, List<int> cars) {
            for (int i = 0; i < order.Length; i++) {
                if (ColourOf(order[i]) != ColourOf(cars[i])) {
                    return false;
                }
            }
            return true;
        }

        static void Arrange(Board board, List<(int x, int y)> cells, int[] order) {
            foreach ((int x, int y) in cells) {
                board.RemoveCar(x, y);
            }

            for (int i = 0; i < cells.Count; i++) {
                board.PlaceCar(cells[i].x, cells[i].y, order[i]);
            }
        }

        // True if a car with a road out would complete a triple with the tray right now.
        internal bool CanCompleteTripleNow() {
            foreach ((int x, int y) in Board.CarsWithRoadOut()) {
                if (Tray.CountOf(ColourOf(Board.CarAt(x, y))) == GameConstants.MatchCount - 1) {
                    return true;
                }
            }
            return false;
        }
    }
}
