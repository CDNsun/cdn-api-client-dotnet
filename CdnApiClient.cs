using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

namespace CDNsun;

public sealed class CdnApiClient
{
    private const string Endpoint = "https://cdnsun.com/api/";
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private readonly AuthenticationHeaderValue authorization;

    public CdnApiClient(string username, string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(username);
        ArgumentException.ThrowIfNullOrEmpty(password);
        if (username.Contains(':'))
            throw new ArgumentException("The API username cannot contain a colon.", nameof(username));

        var credentials = Encoding.UTF8.GetBytes($"{username}:{password}");
        authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
    }

    public Task<JsonElement> GetAsync(string path, object? data = null) =>
        RequestAsync(HttpMethod.Get, path, data);

    public Task<JsonElement> PostAsync(string path, object? data = null) =>
        RequestAsync(HttpMethod.Post, path, data);

    public Task<JsonElement> PutAsync(string path, object? data = null) =>
        RequestAsync(HttpMethod.Put, path, data);

    public Task<JsonElement> DeleteAsync(string path, object? data = null) =>
        RequestAsync(HttpMethod.Delete, path, data);

    private static string Query(object data)
    {
        var parameters = JsonSerializer.SerializeToElement(data);
        if (parameters.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Expected an object with query parameters.", nameof(data));

        var pairs = new List<string>();
        void Add(string name, JsonElement value)
        {
            var text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString()!,
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
                _ => throw new ArgumentException("Expected a string, number or boolean.", nameof(data))
            };
            pairs.Add($"{Uri.EscapeDataString(name)}={Uri.EscapeDataString(text)}");
        }

        foreach (var parameter in parameters.EnumerateObject())
        {
            if (parameter.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in parameter.Value.EnumerateArray())
                    Add(parameter.Name + "[]", item);
            }
            else
            {
                Add(parameter.Name, parameter.Value);
            }
        }
        return pairs.Count == 0 ? "" : "?" + string.Join('&', pairs);
    }

    private async Task<JsonElement> RequestAsync(HttpMethod method, string path, object? data)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.Split('/').Any(part => part is "" or "." or "..") ||
            path.Any(c => c is ':' or '\\' or '#' or '?' or '%' || char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new ArgumentException("Expected a relative CDNsun API path.", nameof(path));

        string url = Endpoint + path;
        byte[] content = [];
        if (data is not null)
        {
            if (method == HttpMethod.Get)
                url += Query(data);
            else
                content = JsonSerializer.SerializeToUtf8Bytes(data);
        }

        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = authorization;
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new ByteArrayContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NoContent)
            return JsonElement.Parse("null");

        var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        JsonElement body;
        try
        {
            if (!Utf8.IsValid(bytes))
                throw new JsonException("Invalid UTF-8 in the CDNsun response.");
            body = JsonElement.Parse(bytes);
        }
        catch (JsonException ex) when (!response.IsSuccessStatusCode)
        {
            throw new ApiException(response.StatusCode, null, ex);
        }

        if (!response.IsSuccessStatusCode || IsError(body))
            throw new ApiException(response.StatusCode, body);

        return body;
    }

    private static bool IsError(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object &&
        ((body.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String && status.ValueEquals("error")) ||
         (body.TryGetProperty("response_code", out var code) && code.ValueKind == JsonValueKind.Number && code.GetDouble() >= 400));

    public sealed class ApiException : Exception
    {
        public HttpStatusCode StatusCode { get; }
        public JsonElement? Body { get; }

        internal ApiException(HttpStatusCode statusCode, JsonElement? body, Exception? inner = null)
            : base(body is { ValueKind: JsonValueKind.Object } json &&
                   json.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                       ? message.GetString() : "CDNsun API error", inner)
        {
            StatusCode = statusCode;
            Body = body;
        }
    }
}
