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

        // Put a car that came out of a garage on (x, y). Only an empty road cell may take it.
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
        public bool CanLeave(int x, int y) {
            if (y == Rows - 1) {
                return true;
            }

            bool[,] seen = new bool[Columns, Rows];
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((x, y));
            seen[x, y] = true;
            while (queue.Count > 0) {
                (int cx, int cy) = queue.Dequeue();
                foreach ((int nx, int ny) in new[] { (cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1) }) {
                    if (!InBounds(nx, ny) || seen[nx, ny]) {
                        continue;
                    }

                    if (_kind[nx, ny] != CellKind.Road || _car[nx, ny] != NoCar) {
                        continue;
                    }

                    if (ny == Rows - 1) {
                        return true;
                    }

                    seen[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }
            return false;
        }
    }
}
