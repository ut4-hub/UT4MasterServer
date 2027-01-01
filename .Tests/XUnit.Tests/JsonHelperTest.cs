using UT4MasterServer.Common.Helpers;
using UT4MasterServer.Formatters;

namespace XUnit.Tests;

public class JsonHelperTest
{
	[Theory]
	[InlineData("{}")]
	[InlineData("{}\0")]
	[InlineData("{\"newAvatar\":\"a\"}\0")]
	public void ParseGameBody_AcceptsObjects(string body) => Assert.NotNull(JsonHelper.ParseGameBody(body));

	[Theory]
	[InlineData("")]
	[InlineData("[1]")]
	[InlineData("{")]
	public void ParseGameBody_RejectsOtherInput(string body) => Assert.Null(JsonHelper.ParseGameBody(body));

	[Fact]
	public void TryParseNames_ReadsArray()
	{
		Assert.True(StatisticBaseInputFormatter.TryParseNames("[\"kills\",\"deaths\"]\0", out var names));
		Assert.Equal(new[] { "kills", "deaths" }, names);
	}

	[Theory]
	[InlineData("{\"kills\":1}")]
	[InlineData("[1]")]
	[InlineData("")]
	public void TryParseNames_RejectsOtherInput(string body) => Assert.False(StatisticBaseInputFormatter.TryParseNames(body, out _));
}
