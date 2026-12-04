using Sprouty.Application.Common;
using Sprouty.Application.Exceptions;
using Sprouty.Tests.Fakes;

namespace Sprouty.Tests
{
    // Typo-tolerant plant-type search (English and Arabic).
    public class SearchTests
    {
        private static async Task<List<string>> SearchAsync(string query)
        {
            var results = await new TestStore().PlantTypeService().SearchAsync(query);
            return results.Select(t => t.NameEn).ToList();
        }

        [Theory]
        [InlineData("m", "Mint")]
        [InlineData("mint", "Mint")]
        [InlineData("mnit", "Mint")]
        [InlineData("basl", "Basil")]
        [InlineData("BASIL", "Basil")]
        [InlineData("نعنع", "Mint")]
        [InlineData("زهر", "Flowers")]
        [InlineData("cactsu", "Cactus")]
        public async Task The_best_match_comes_first(string query, string expectedFirst)
        {
            var results = await SearchAsync(query);

            Assert.Equal(expectedFirst, results.First());
        }

        [Theory]
        [InlineData("xyz")]
        [InlineData("q")]
        public async Task Nonsense_finds_nothing(string query)
        {
            Assert.Empty(await SearchAsync(query));
        }

        [Fact]
        public async Task One_letter_only_matches_names_that_start_with_it()
        {
            var results = await SearchAsync("b");

            Assert.Equal(new List<string> { "Basil" }, results);
        }

        [Fact]
        public async Task No_query_returns_all_types()
        {
            Assert.Equal(4, (await SearchAsync("")).Count);
        }

        [Fact]
        public async Task Query_longer_than_50_characters_is_rejected()
        {
            await Assert.ThrowsAsync<ValidationException>(() => SearchAsync(new string('a', 51)));
        }

        [Fact]
        public void Arabic_letters_and_diacritics_are_normalized()
        {
            Assert.Equal(TextSearch.Normalize("ريحان"), TextSearch.Normalize("رَيحان"));
            Assert.Equal(TextSearch.Normalize("اكليل"), TextSearch.Normalize("إكليل"));
        }
    }
}
