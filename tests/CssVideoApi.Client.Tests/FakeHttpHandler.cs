using System.Net;

namespace CssVideoApi.Client.Tests;

/// <summary>
/// HttpMessageHandler-двойник: запоминает последний запрос и отвечает предустановленным ответом.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    public byte[]? LastMultipartBody { get; private set; }

    public string LastMultipartContentType { get; private set; } = string.Empty;

    public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

    public string ResponseJson { get; set; } = "{}";

    public byte[] ResponseBytes { get; set; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        if (request.Content is MultipartFormDataContent multipart)
        {
            LastMultipartBody = await multipart.ReadAsByteArrayAsync(cancellationToken);
            LastMultipartContentType = multipart.Headers.ContentType?.ToString() ?? string.Empty;
        }

        return new HttpResponseMessage(StatusCode)
        {
            Content = ResponseBytes.Length > 0
                ? new ByteArrayContent(ResponseBytes)
                : new StringContent(ResponseJson, System.Text.Encoding.UTF8, "application/json"),
        };
    }
}
