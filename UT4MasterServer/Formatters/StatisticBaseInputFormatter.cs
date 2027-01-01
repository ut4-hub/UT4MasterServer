using Microsoft.AspNetCore.Mvc.Formatters;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using UT4MasterServer.Models.Database;

namespace UT4MasterServer.Formatters;

/// <summary>
/// Body of POST stats/accountId/{id}/bulk: either statistics to store or names of statistics to read.
/// </summary>
public sealed record StatisticsBulkRequest(StatisticBase? Statistics, string[]? Names);

public sealed class StatisticBaseInputFormatter : InputFormatter
{
	public StatisticBaseInputFormatter()
	{
		SupportedMediaTypes.Add("application/json");
	}

	public override async Task<InputFormatterResult> ReadRequestBodyAsync(InputFormatterContext context)
	{
		using var reader = new StreamReader(context.HttpContext.Request.Body);

		var rawValue = await reader.ReadToEndAsync();

		if (TryParseNames(rawValue, out string[]? names))
		{
			return InputFormatterResult.Success(new StatisticsBulkRequest(null, names));
		}

		if (!TryParse(rawValue, out StatisticBase? newObject))
		{
			return InputFormatterResult.Failure();
		}

		return InputFormatterResult.Success(new StatisticsBulkRequest(newObject, null));
	}

	internal static bool TryParseNames(string rawValue, [NotNullWhen(true)] out string[]? names)
	{
		names = null;

		var json = rawValue.TrimEnd('\0').Trim();
		if (!json.StartsWith('['))
		{
			return false;
		}

		try
		{
			names = JsonSerializer.Deserialize<string[]>(json);
		}
		catch (JsonException)
		{
			return false;
		}

		return names is not null;
	}

	internal static bool TryParse(string rawValue, [NotNullWhen(true)] out StatisticBase? result)
	{
		result = null;

		// the game terminates this json body with a trailing NUL character.
		// strip it only when present instead of blindly removing the last
		// character, which corrupted well-formed bodies and threw on empty ones.
		var json = rawValue.TrimEnd('\0');
		if (string.IsNullOrWhiteSpace(json))
		{
			return false;
		}

		try
		{
			result = JsonSerializer.Deserialize<StatisticBase>(json);
		}
		catch (JsonException)
		{
			return false;
		}

		// result is null when the body was the json literal "null"
		return result is not null;
	}

	protected override bool CanReadType(Type type)
	{
		return type == typeof(StatisticsBulkRequest);
	}
}
