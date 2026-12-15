using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public enum SolveResult { Solvable, Unsolvable, Unknown }

    public readonly struct SolverStep {
        public readonly bool FromWaiting;
        public readonly int X, Y; // Waiting-row taps use X as the index.

        public SolverStep(bool fromWaiting, int x, int y) {
            FromWaiting = fromWaiting;
            X = x;
            Y = y;
        }
    }

    // Can the game still be won without boosters? Depth-first search over taps that remembers
    // dead ends (03_LEVELS_AND_DIFFICULTY.md section 2). Unknown means the state limit ran out;
    // callers treat it as "not proven", never as solvable.
    public static class Solver {
        public static SolveResult Solve(GameState start, int stateLimit) => Solve(start, stateLimit, null);

        public static SolveResult Solve(GameState start, int stateLimit, List<SolverStep> solution) {
            solution?.Clear();
            var search = new Search(stateLimit, solution);
            if (search.Run(start.Clone())) {
                solution?.Reverse();
                return SolveResult.Solvable;
            }

            return search.HitLimit ? SolveResult.Unknown : SolveResult.Unsolvable;
        }

        sealed class Search {
            readonly int _limit;
            readonly List<SolverStep> _solution;
            readonly HashSet<StateKey> _deadEnds = new HashSet<StateKey>();
            int _visited;

            public bool HitLimit { get; private set; }

            public Search(int limit, List<SolverStep> solution) {
                _limit = limit;
                _solution = solution;
            }

            public bool Run(GameState state) {
                if (state.IsWon) {
                    return true;
                }

                if (state.IsLost) {
                    return false;
                }

                StateKey key = StateKey.Of(state);
                if (_deadEnds.Contains(key)) {
                    return false;
                }

                if (++_visited > _limit) {
                    HitLimit = true;
                    return false;
                }

                foreach (Move move in OrderedMoves(state)) {
                    GameState next = state.Clone();
                    move.ApplyTo(next);
                    if (Run(next)) {
                        _solution?.Add(move.Step);
                        return true;
                    }

                    if (HitLimit) {
                        return false; // not a proven dead end, so do not remember it
                    }
                }

                _deadEnds.Add(key);
                return false;
            }

            // Colours that complete a triple now first, then colours already in the tray, then the rest.
            static List<Move> OrderedMoves(GameState state) {
                var moves = new List<Move>();
                foreach ((int x, int y) in state.Board.CarsWithRoadOut()) {
                    moves.Add(new Move(false, x, y, Priority(state, state.Board.CarAt(x, y))));
                }

                for (int i = 0; i < state.WaitingRow.Cars.Count; i++) {
                    moves.Add(new Move(true, i, 0, Priority(state, state.WaitingRow.Cars[i])));
                }

                // A stable sort keeps reading order within a priority, so results are repeatable.
                var ordered = new List<Move>(moves.Count);
                for (int p = 0; p < GameConstants.MatchCount; p++) {
                    foreach (Move move in moves) {
                        if (move.Priority == p) {
                            ordered.Add(move);
                        }
                    }
                }
                return ordered;
            }

            static int Priority(GameState state, int car) {
                int inTray = state.Tray.CountOf(state.ColourOf(car));
                return GameConstants.MatchCount - 1 - Math.Min(inTray, GameConstants.MatchCount - 1);
            }
        }

        readonly struct Move {
            public readonly SolverStep Step;
            public readonly int Priority;

            public Move(bool fromWaiting, int x, int y, int priority) {
                Step = new SolverStep(fromWaiting, x, y);
                Priority = priority;
            }

            public void ApplyTo(GameState state) {
                if (Step.FromWaiting) {
                    state.TapWaiting(Step.X);
                }
                else {
                    state.Tap(Step.X, Step.Y);
                }
            }
        }

        // The cars not yet taken fix the whole state: garages release in a fixed order, and the tray
        // holds (cars taken of each colour) mod 3, so the tray itself need not be part of the key.
        readonly struct StateKey : IEquatable<StateKey> {
            readonly ulong[] _bits;
            readonly int _hash;

            StateKey(ulong[] bits) {
                _bits = bits;
                int hash = 17;
                foreach (ulong word in bits) {
                    hash = hash * 31 + word.GetHashCode();
                }
                _hash = hash;
            }

            public static StateKey Of(GameState state) {
                ulong[] bits = new ulong[(state.CarTotal + 63) / 64];
                void Mark(int car) => bits[car / 64] |= 1UL << (car % 64);

                foreach ((int x, int y) in state.Board.CarCells()) {
                    Mark(state.Board.CarAt(x, y));
                }

                foreach (Garage garage in state.Garages) {
                    foreach (int car in garage.Cars) {
                        Mark(car);
                    }
                }

                foreach (int car in state.WaitingRow.Cars) {
                    Mark(car);
                }
                return new StateKey(bits);
            }

            public bool Equals(StateKey other) {
                if (_bits.Length != other._bits.Length) {
                    return false;
                }

                for (int i = 0; i < _bits.Length; i++) {
                    if (_bits[i] != other._bits[i]) {
                        return false;
                    }
                }
                return true;
            }

            public override bool Equals(object obj) => obj is StateKey other && Equals(other);
            public override int GetHashCode() => _hash;
        }
    }
}
