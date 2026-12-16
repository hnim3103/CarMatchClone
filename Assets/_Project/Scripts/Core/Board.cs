using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public enum CellKind { Road, Wall, Garage }

    // The grid only: what stands on each cell and whether a car has a road out (rule 2).
    // A garage cell blocks the road like a wall; its cars live in Garage until they come out.
    public sealed class Board {
        public const int NoCar = -1;

        readonly CellKind[,] _kind;
        readonly int[,] _car; // car id per cell, or NoCar

        public int Columns { get; }
        public int Rows { get; }

        // newCar hands out the car ids, so ids stay unique across the board, garages and tray.
        public Board(string[] rows, Func<char, int> newCar) {
            Rows = rows.Length;
            Columns = rows[0].Length;
            _kind = new CellKind[Columns, Rows];
            _car = new int[Columns, Rows];

            for (int y = 0; y < Rows; y++) {
                for (int x = 0; x < Columns; x++) {
                    char c = rows[y][x];
                    _kind[x, y] = c == LevelData.Wall ? CellKind.Wall : c == LevelData.Garage ? CellKind.Garage : CellKind.Road;
                    // Ids follow reading order, so the same file always gives the same ids.
                    _car[x, y] = LevelData.IsColour(c) ? newCar(c) : NoCar;
                }
            }
        }

        // Copy for the solver and the shuffle; cell kinds never change, so they are shared.
        Board(Board other) {
            Rows = other.Rows;
            Columns = other.Columns;
            _kind = other._kind;
            _car = (int[,])other._car.Clone();
        }

        public Board Clone() => new Board(this);

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Columns && y < Rows;
        public CellKind KindAt(int x, int y) => _kind[x, y];
        public int CarAt(int x, int y) => _car[x, y];

        public bool IsEmpty {
            get {
                for (int y = 0; y < Rows; y++) {
                    for (int x = 0; x < Columns; x++) {
                        if (_car[x, y] != NoCar) {
                            return false;
                        }
                    }
                }
                return true;
            }
        }

        public int CarCount {
            get {
                int count = 0;
                foreach (int car in _car) {
                    if (car != NoCar) {
                        count++;
                    }
                }
                return count;
            }
        }

        // Cells holding a car, in reading order (top-left first).
        public List<(int x, int y)> CarCells() {
            var cells = new List<(int x, int y)>();
            for (int y = 0; y < Rows; y++) {
                for (int x = 0; x < Columns; x++) {
                    if (_car[x, y] != NoCar) {
                        cells.Add((x, y));
                    }
                }
            }
            return cells;
        }

        // Every car that can leave now, in reading order. One flood fill from the bottom row instead of
        // one search per car: the solver and the magnet call this far more often than a tap does.
        public List<(int x, int y)> CarsWithRoadOut() {
            bool[,] open = new bool[Columns, Rows];
            var queue = new Queue<(int x, int y)>();
            for (int x = 0; x < Columns; x++) {
                if (IsEmptyRoad(x, Rows - 1)) {
                    open[x, Rows - 1] = true;
                    queue.Enqueue((x, Rows - 1));
                }
            }

            while (queue.Count > 0) {
                (int cx, int cy) = queue.Dequeue();
                foreach ((int nx, int ny) in Neighbours(cx, cy)) {
                    if (InBounds(nx, ny) && !open[nx, ny] && IsEmptyRoad(nx, ny)) {
                        open[nx, ny] = true;
                        queue.Enqueue((nx, ny));
                    }
                }
            }

            var cars = new List<(int x, int y)>();
            for (int y = 0; y < Rows; y++) {
                for (int x = 0; x < Columns; x++) {
                    if (_car[x, y] == NoCar) {
                        continue;
                    }

                    bool canLeave = y == Rows - 1;
                    foreach ((int nx, int ny) in Neighbours(x, y)) {
                        canLeave |= InBounds(nx, ny) && open[nx, ny];
                    }

                    if (canLeave) {
                        cars.Add((x, y));
                    }
                }
            }
            return cars;
        }

        bool IsEmptyRoad(int x, int y) => _kind[x, y] == CellKind.Road && _car[x, y] == NoCar;

        static (int x, int y)[] Neighbours(int x, int y) => new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) };

        // Put a car on (x, y): out of a garage, back by Undo, or moved by Shuffle. Only an empty road cell may take it.
        public void PlaceCar(int x, int y, int carId) {
            if (KindAt(x, y) != CellKind.Road || CarAt(x, y) != NoCar) {
                // A caller bug, not a player action: fail loudly instead of losing the car.
                throw new InvalidOperationException($"Cannot place car {carId} on ({x},{y}).");
            }

            _car[x, y] = carId;
        }

        public int RemoveCar(int x, int y) {
            int car = _car[x, y];
            _car[x, y] = NoCar;
            return car;
        }

        // A car leaves if a chain of empty road cells (4 directions) joins it to the bottom row.
        public bool CanLeave(int x, int y) => TryFindExit(x, y, null);

        // Same search as CanLeave, but also fills `path` (when given) with the shortest road from the car's
        // cell to a bottom-row cell, both ends included, so the view can drive the car along it.
        public bool TryFindExit(int x, int y, List<(int x, int y)> path) {
            path?.Clear();
            if (y == Rows - 1) {
                path?.Add((x, y));
                return true;
            }

            var from = new (int x, int y)?[Columns, Rows];
            from[x, y] = (x, y);
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((x, y));
            while (queue.Count > 0) {
                (int cx, int cy) = queue.Dequeue();
                foreach ((int nx, int ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) }) {
                    if (!InBounds(nx, ny) || from[nx, ny] != null) {
                        continue;
                    }

                    if (_kind[nx, ny] != CellKind.Road || _car[nx, ny] != NoCar) {
                        continue;
                    }

                    from[nx, ny] = (cx, cy);
                    if (ny == Rows - 1) {
                        if (path != null) {
                            for ((int x, int y) cell = (nx, ny); cell != (x, y); cell = from[cell.x, cell.y].Value) {
                                path.Add(cell);
                            }
                            path.Add((x, y));
                            path.Reverse();
                        }
                        return true;
                    }

                    queue.Enqueue((nx, ny));
                }
            }
            return false;
        }
    }
}
