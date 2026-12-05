using PictNet;
using PictTests.TestUtil;

namespace PictTests
{
    [TestClass]
    public sealed class PictTest
    {
        [TestMethod]
        public void GenerateIndices_1_3_3_4_MatchesExpectedSequence()
        {
            var counts = new[] { 1, 3, 3, 4 };

            var order = 2;

            var rows = Pict.GenerateIndices(counts, (uint)order);

            List<List<int>> expected =
            [
                [0, 0, 1, 3],
                [0, 2, 1, 1],
                [0, 2, 0, 3],
                [0, 1, 2, 1],
                [0, 0, 0, 1],
                [0, 0, 2, 2],
                [0, 2, 0, 2],
                [0, 2, 2, 0],
                [0, 1, 0, 3],
                [0, 1, 1, 2],
                [0, 0, 2, 3],
                [0, 1, 0, 0],
                [0, 0, 1, 0]
            ];

            Assert.HasCount(expected.Count, rows, "Unexpected row count.");

            foreach (var (row, expectedRow) in rows.Zip(expected))
            {
                Assert.HasCount(counts.Length, row, "Unexpected column count in a row.");
                CollectionAssert.AreEqual(expectedRow, row);
            }

            AssertAllPairsPresent(rows, counts, order);
        }

        [TestMethod]
        public void AssertSeedAffectsOutcome()
        {
            var counts = new[] { 1, 3, 3, 4 };

            var order = 2;

            var rows123 = Pict.GenerateIndices(counts, (uint)order, seed: 123);
            var rows456 = Pict.GenerateIndices(counts, (uint)order, seed: 456);

            AssertAllPairsPresent(rows123, counts, order);
            AssertAllPairsPresent(rows456, counts, order);

            Assert.AreEqual(rows123.Count, rows456.Count, 2, "Mismatched row count."); // Count should be relatively close. A different seed may cause a difference in row count.

            foreach (var (row123, row456) in rows123.Zip(rows456))
            {
                Assert.HasCount(row123.Count, row456, "Mismatched count within row.");
            }

            var flattened123 = rows123.SelectMany(l => l);
            var flattened456 = rows456.SelectMany(l => l);


            Assert.IsTrue(flattened123.Zip(flattened456).Any(pair => pair.First != pair.Second)); // there should be at least one difference between seeds
        }


        [TestMethod]
        [DynamicData(nameof(AllPairsCases))]
        public void TestAllPairsPresent(List<int> valueCounts, int order, int seed)
        {
            var rows = Pict.GenerateIndices(valueCounts, (uint)order);
            AssertAllPairsPresent(rows, valueCounts, order);
        }

        [TestMethod]
        public void TestCombinations()
        {
            List<IList<string>> parameterOptions =
            [
                ["A1"],
                ["B1", "B2", "B3"],
                ["C1", "C2", "C3"],
                ["D1", "D2", "D3", "D4"]
            ];

            var order = 2;

            var combinations = Pict.GenerateCombinations(parameterOptions, order);

            List<List<string>> expected =
            [
                ["A1", "B1", "C2", "D4"],
                ["A1", "B3", "C2", "D2"],
                ["A1", "B3", "C1", "D4"],
                ["A1", "B2", "C3", "D2"],
                ["A1", "B1", "C1", "D2"],
                ["A1", "B1", "C3", "D3"],
                ["A1", "B3", "C1", "D3"],
                ["A1", "B3", "C3", "D1"],
                ["A1", "B2", "C1", "D4"],
                ["A1", "B2", "C2", "D3"],
                ["A1", "B1", "C3", "D4"],
                ["A1", "B2", "C1", "D1"],
                ["A1", "B1", "C2", "D1"]
            ];

            Assert.HasCount(expected.Count, combinations, "Unexpected combination count.");

            foreach (var (combination, expectedCombination) in combinations.Zip(expected))
            {
                Assert.HasCount(parameterOptions.Count, combination, "Unexpected parameter count in a combination.");
                CollectionAssert.AreEqual(expectedCombination, combination);
            }
        }

        /// <summary>
        /// The native engine used to share its random state and combination ids across the process,
        /// so concurrent calls with identical input sometimes returned different rows.
        /// </summary>
        [TestMethod]
        public void GenerateIndices_Concurrent_MatchesSequential()
        {
            var counts = new[] { 4, 2, 2, 2, 2 };
            string Describe(List<List<int>> rows) => string.Join(" | ", rows.Select(row => string.Join(",", row)));

            var expected = Describe(Pict.GenerateIndices(counts));

            var results = new string[4000];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i => results[i] = Describe(Pict.GenerateIndices(counts)));

            var mismatchCount = results.Count(result => result != expected);
            Assert.AreEqual(0, mismatchCount, $"{mismatchCount} of {results.Length} concurrent calls returned different rows than a sequential call");
        }

        /// <summary>
        /// The rows for a given input and seed must be the same on every platform, so each case is compared
        /// against rows that are checked in (<c>ExpectedRows.txt</c>) instead of rows generated on this machine.
        /// </summary>
        [TestMethod]
        [DynamicData(nameof(ExpectedRowsCases))]
        public void GenerateIndices_MatchesCheckedInRows(string input)
        {
            var parts = input.Split(';');
            var counts = parts[0].Split(',').Select(int.Parse).ToList();
            var order = int.Parse(parts[1]);
            var seed = uint.Parse(parts[2]);

            var rows = Pict.GenerateIndices(counts, (uint)order, seed);

            Assert.AreEqual(ExpectedRows.Value[input], DescribeRows(rows), $"Rows for {input} differ from ExpectedRows.txt");

            foreach (var row in rows)
            {
                Assert.HasCount(counts.Count, row, "Unexpected column count in a row.");
                Assert.IsTrue(row.Zip(counts).All(pair => pair.First >= 0 && pair.First < pair.Second), "Row holds an index outside its parameter's range.");
            }

            AssertAllPairsPresent(rows, counts, order);
        }

        /// <summary>
        /// Same as <see cref="GenerateIndices_Concurrent_MatchesSequential"/>, but against the checked-in rows and
        /// with different inputs and seeds running at the same time.
        /// </summary>
        [TestMethod]
        public void GenerateIndices_ConcurrentMixedInputs_MatchCheckedInRows()
        {
            var inputs = ExpectedRows.Value.Keys.Where(input => ExpectedRows.Value[input].Length < 400).ToList();
            Assert.IsGreaterThan(5, inputs.Count);

            var mismatchCount = 0;
            Parallel.For(0, 4000, new ParallelOptions { MaxDegreeOfParallelism = 16 }, i =>
            {
                var input = inputs[i % inputs.Count];
                var parts = input.Split(';');
                var rows = Pict.GenerateIndices(parts[0].Split(',').Select(int.Parse).ToList(), uint.Parse(parts[1]), uint.Parse(parts[2]));
                if (DescribeRows(rows) != ExpectedRows.Value[input]) Interlocked.Increment(ref mismatchCount);
            });

            Assert.AreEqual(0, mismatchCount, $"{mismatchCount} concurrent calls returned different rows than ExpectedRows.txt");
        }

        private static string DescribeRows(List<List<int>> rows) => string.Join(" ", rows.Select(row => string.Join(",", row)));

        /// <summary>Input ("counts;order;seed") to expected rows, from ExpectedRows.txt</summary>
        private static readonly Lazy<Dictionary<string, string>> ExpectedRows = new(() =>
            File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "ExpectedRows.txt"))
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(line => line.Split(" => "))
                .ToDictionary(parts => parts[0], parts => parts[1]));

        public static IEnumerable<object[]> ExpectedRowsCases() => ExpectedRows.Value.Keys.Select(input => new object[] { input });

        public static IEnumerable<object[]> AllPairsCases()
        {
            yield return new object[] { new List<int> { 2, 2 }, 2, 1 };
            yield return new object[] { new List<int> { 2, 3 }, 3, 2 };
            yield return new object[] { new List<int> { 3, 3, 3 }, 2, 3 };
            yield return new object[] { new List<int> { 2, 2, 2, 2 }, 2, 0 };
            yield return new object[] { new List<int> { 2, 3, 4 }, 3, 0 };
        }


        private void AssertAllPairsPresent(List<List<int>> rows, IList<int> valueCounts, int order)
        {
            var combinations = CombinationGenerator.GenerateAllCombinations(valueCounts, order);
            foreach (var combo in combinations)
            {
                Assert.IsTrue(rows.Any(row => row.ContainsCombination(combo)));
            }
        }
    }
}
