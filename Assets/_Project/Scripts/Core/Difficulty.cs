using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public readonly struct Measurement {
        public readonly int Wins, Losses;
        public double WinRate => Wins == 0 ? 0 : Wins / ((double)Wins + Losses);
        public double D => Math.Log((Losses + 0.5) / (Wins + 0.5));

        public Measurement(int wins, int losses) {
            Wins = wins;
            Losses = losses;
        }
    }

    public static class Difficulty {
        public static Measurement MeasureCareless(LevelData level, int games, int seed) =>
            Measure(games, seed, random => PlayCareless(new GameState(level), random));

        public static Measurement MeasureCareful(LevelData level, int games, int seed) =>
            Measure(games, seed, random => PlayCareful(level, random));

        static Measurement Measure(int games, int seed, Func<Random, bool> play) {
            if (games < 0) {
                throw new ArgumentOutOfRangeException(nameof(games));
            }

            var random = new Random(seed);
            int wins = 0;
            for (int i = 0; i < games; i++) {
                if (play(random)) {
                    wins++;
                }
            }
            return new Measurement(wins, games - wins);
        }

        static List<SolverStep> LegalMoves(GameState state) {
            var moves = new List<SolverStep>();
            foreach ((int x, int y) in state.Board.CarsWithRoadOut()) {
                moves.Add(new SolverStep(false, x, y));
            }
            for (int i = 0; i < state.WaitingRow.Cars.Count; i++) {
                moves.Add(new SolverStep(true, i, 0));
            }
            return moves;
        }

        static void Apply(GameState state, SolverStep move) {
            if (move.FromWaiting) {
                state.TapWaiting(move.X);
            }
            else {
                state.Tap(move.X, move.Y);
            }
        }

        public static bool PlayCareless(GameState state, Random random) {
            var candidates = new List<SolverStep>();
            while (!state.IsLost && !state.IsWon) {
                candidates.Clear();
                int bestCount = -1;
                foreach (SolverStep move in LegalMoves(state)) {
                    int car = move.FromWaiting ? state.WaitingRow.Cars[move.X] : state.Board.CarAt(move.X, move.Y);
                    int count = state.Tray.CountOf(state.ColourOf(car));
                    if (count > bestCount) {
                        bestCount = count;
                        candidates.Clear();
                    }
                    if (count == bestCount) {
                        candidates.Add(move);
                    }
                }
                if (candidates.Count == 0) {
                    return false;
                }
                Apply(state, candidates[random.Next(candidates.Count)]);
            }
            return state.IsWon;
        }

        public static bool PlayCareful(LevelData level, Random random, int samples = 16, int solverLimit = 2000) {
            if (samples < 1) {
                throw new ArgumentOutOfRangeException(nameof(samples));
            }

            var state = new GameState(level);
            while (!state.IsLost && !state.IsWon) {
                List<SolverStep> moves = LegalMoves(state);
                if (moves.Count == 0) {
                    return false;
                }

                SolverStep best = moves[0];
                int bestWins = -1;
                foreach (SolverStep move in moves) {
                    int wins = 0;
                    for (int i = 0; i < samples; i++) {
                        GameState trial = state.Clone();
                        // Shuffle before the move: a move that frees a garage door must not reveal the real next car.
                        ShuffleHidden(trial, random);
                        Apply(trial, move);
                        if (Solver.Solve(trial, solverLimit) == SolveResult.Solvable) {
                            wins++;
                        }
                    }
                    if (wins > bestWins) {
                        bestWins = wins;
                        best = move;
                    }
                }
                Apply(state, best);
            }
            return state.IsWon;
        }

        static void ShuffleHidden(GameState state, Random random) {
            // Permuting IDs among hidden slots keeps every car unique and its colour fixed across clones.
            var cars = new List<int>();
            foreach (Garage garage in state.Garages) {
                cars.AddRange(garage.Cars);
            }
            for (int i = cars.Count - 1; i > 0; i--) {
                int j = random.Next(i + 1);
                (cars[i], cars[j]) = (cars[j], cars[i]);
            }
            int next = 0;
            foreach (Garage garage in state.Garages) {
                for (int i = 0; i < garage.Count; i++) {
                    garage.SetHiddenCar(i, cars[next++]);
                }
            }
        }
    }
}
