using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UT4MasterServer.Common.Helpers;

public static class JsonHelper
{
	/// <summary>
	/// Options for hand built responses. Non-ascii names and base64 tokens are written as they are
	/// instead of as \uXXXX escapes.
	/// </summary>
	public static readonly JsonSerializerOptions ResponseOptions = new()
	{
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	/// <summary>
	/// Parses a request body sent by the game, which may end with a NUL character.
	/// Returns null when the body is not a json object.
	/// </summary>
	public static JsonObject? ParseGameBody(string body)
	{
		try
		{
			return JsonNode.Parse(body.TrimEnd('\0'), documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true }) as JsonObject;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
