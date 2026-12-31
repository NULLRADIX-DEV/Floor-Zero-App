using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace FloorZero.Guard;

internal static partial class HostClient
{
    private const int MaxAnswer = 64 * 1024;

    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    public static async Task<HostAnswer> AskAsync()
    {
        using var timeout = new CancellationTokenSource(Limit);
        var address = Variable("FLOORZERO_GUARD_URL");
        var token = Variable("FLOORZERO_GUARD_TOKEN");
        if (!LoopbackAddress().IsMatch(address))
        {
            throw new Refusal("Die Adresse des Hosts ist ungültig.");
        }

        var input = await HookInput.ReadAsync(timeout.Token);
        using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false })
        {
            MaxResponseContentBufferSize = MaxAnswer,
            Timeout = Limit,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{address}/guard") { Content = new ByteArrayContent(input.Bytes) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, timeout.Token);
        return response.StatusCode == HttpStatusCode.OK
            ? HostAnswer.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token), input.Stage)
            : throw new Refusal($"Der Host antwortet mit Status {(int)response.StatusCode}.");
    }

    private static string Variable(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : throw new Refusal($"Die Variable {name} fehlt.");

    [GeneratedRegex(@"^http://127\.0\.0\.1:[0-9]{1,5}\z")]
    private static partial Regex LoopbackAddress();
}
