using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    // Two design measurements for the level tool (decision 35). They warn the designer and never reject a
    // level: win rates can look right on a board with one forced order or with its colours in clumps.
    public sealed class LevelReview {
        public const double MaxForcedShare = 0.2;
        public const double MinClumpChance = 0.01;
        const int SolverLimit = 60000;

        public int Decisions { get; private set; }  // turns with two or more cars free to leave
        public int Forced { get; private set; }     // decisions where only one car keeps the level winnable
        public int SamePairs { get; private set; }  // same-colour neighbours on the opening board
        public double ShuffledPairs { get; private set; }  // average after shuffling the same cars
        public double ClumpChance { get; private set; }    // share of shuffles with at least as many pairs
        public double ForcedShare => Decisions == 0 ? 0 : (double)Forced / Decisions;

        public static LevelReview Measure(LevelData level, int seed, int games = 10, int shuffles = 5000, Func<bool> cancelled = null) {
            var review = new LevelReview();
            for (int i = 0; i < games; i++) {
                review.PlayWinningGame(level, new Random(seed + i), cancelled);
            }
            review.CompareWithShuffles(new GameState(level), new Random(seed), shuffles, cancelled);
            return review;
        }

        public List<string> Warnings() {
            var warnings = new List<string>();
            if (Decisions == 0) {
                warnings.Add("Only one way to play: the player never has a choice of cars.");
            }
            else if (ForcedShare > MaxForcedShare) {
                warnings.Add(FormattableString.Invariant($"Too strict: {ForcedShare:0%} of choices have only one safe car (warning above {MaxForcedShare:0%})."));
            }
            if (SamePairs > 0 && ClumpChance < MinClumpChance) {
                warnings.Add(FormattableString.Invariant($"Colours stand together: {SamePairs} same-colour neighbours, {ShuffledPairs:0.0} expected by chance."));
            }
            return warnings;
        }

        // Follows a random game that stays winnable and counts how many choices were safe at each turn.
        void PlayWinningGame(LevelData level, Random random, Func<bool> cancelled) {
            var state = new GameState(level);
            while (!state.IsWon) {
                LevelAcceptance.CheckCancellation(cancelled);
                List<(int x, int y)> cars = state.Board.CarsWithRoadOut();
                var safe = new List<(int x, int y)>();
                bool unknown = false;
                foreach ((int x, int y) in cars) {
                    GameState next = state.Clone();
                    next.Tap(x, y);
                    SolveResult result = Solver.Solve(next, SolverLimit);
                    unknown |= result == SolveResult.Unknown;
                    if (result == SolveResult.Solvable) {
                        safe.Add((x, y));
                    }
                }
                if (safe.Count == 0) {
                    return; // not solvable, or not proven within the limit
                }
                if (cars.Count > 1) {
                    Decisions++;
                    if (safe.Count == 1 && !unknown) {
                        Forced++;
                    }
                }
                (int safeX, int safeY) = safe[random.Next(safe.Count)];
                state.Tap(safeX, safeY);
            }
        }

        void CompareWithShuffles(GameState state, Random random, int shuffles, Func<bool> cancelled) {
            List<(int x, int y)> cells = state.Board.CarCells();
            var colours = new char[cells.Count];
            var neighbours = new List<(int a, int b)>();
            for (int i = 0; i < cells.Count; i++) {
                colours[i] = state.ColourOf(state.Board.CarAt(cells[i].x, cells[i].y));
                for (int j = 0; j < i; j++) {
                    if (Math.Abs(cells[i].x - cells[j].x) + Math.Abs(cells[i].y - cells[j].y) == 1) {
                        neighbours.Add((i, j));
                    }
                }
            }

            SamePairs = CountSame(colours, neighbours);
            long total = 0;
            int asClumped = 0;
            for (int n = 0; n < shuffles; n++) {
                LevelAcceptance.CheckCancellation(cancelled);
                for (int i = colours.Length - 1; i > 0; i--) {
                    int j = random.Next(i + 1);
                    (colours[i], colours[j]) = (colours[j], colours[i]);
                }
                int same = CountSame(colours, neighbours);
                total += same;
                if (same >= SamePairs) {
                    asClumped++;
                }
            }
            ShuffledPairs = shuffles == 0 ? 0 : (double)total / shuffles;
            ClumpChance = shuffles == 0 ? 1 : (double)asClumped / shuffles;
        }

        static int CountSame(char[] colours, List<(int a, int b)> neighbours) {
            int same = 0;
            foreach ((int a, int b) in neighbours) {
                if (colours[a] == colours[b]) {
                    same++;
                }
            }
            return same;
        }
    }
}
