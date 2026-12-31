using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Speaks the tus protocol and the folder API to a test server.</summary>
internal static class TusTestClient
{
    public static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        return bytes;
    }

    public static HttpRequestMessage TusRequest(HttpMethod httpMethod, string path)
    {
        var httpRequestMessage = new HttpRequestMessage(httpMethod, path);
        httpRequestMessage.Headers.Add("Tus-Resumable", "1.0.0");
        return httpRequestMessage;
    }

    public static HttpRequestMessage CreateUploadRequest(string fileName, long length, Guid? parentId, Guid? replaceId = null)
    {
        var httpRequestMessage = TusRequest(HttpMethod.Post, "/api/uploads");
        httpRequestMessage.Headers.Add("Upload-Length", length.ToString(CultureInfo.InvariantCulture));
        var metadata = "filename " + Convert.ToBase64String(Encoding.UTF8.GetBytes(fileName));
        if (parentId is not null)
        {
            metadata += ",parentId " + Convert.ToBase64String(Encoding.UTF8.GetBytes(parentId.Value.ToString()));
        }

        if (replaceId is not null)
        {
            metadata += ",replace " + Convert.ToBase64String(Encoding.UTF8.GetBytes(replaceId.Value.ToString()));
        }

        httpRequestMessage.Headers.Add("Upload-Metadata", metadata);
        return httpRequestMessage;
    }

    public static async Task<string> CreateUploadAsync(HttpClient httpClient, string fileName, long length, Guid? parentId = null)
    {
        using var httpRequestMessage = CreateUploadRequest(fileName, length, parentId);
        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage);
        Assert.Equal(HttpStatusCode.Created, httpResponseMessage.StatusCode);
        return httpResponseMessage.Headers.Location!.OriginalString;
    }

    public static async Task<HttpResponseMessage> SendPatchAsync(HttpClient httpClient, string location, long offset, byte[] bytes)
    {
        using var httpRequestMessage = TusRequest(HttpMethod.Patch, location);
        httpRequestMessage.Headers.Add("Upload-Offset", offset.ToString(CultureInfo.InvariantCulture));
        httpRequestMessage.Content = new ByteArrayContent(bytes);
        httpRequestMessage.Content.Headers.ContentType = new MediaTypeHeaderValue("application/offset+octet-stream");
        return await httpClient.SendAsync(httpRequestMessage);
    }

    public static async Task<long> PatchAsync(HttpClient httpClient, string location, long offset, byte[] bytes)
    {
        using var httpResponseMessage = await SendPatchAsync(httpClient, location, offset, bytes);
        Assert.Equal(HttpStatusCode.NoContent, httpResponseMessage.StatusCode);
        return long.Parse(httpResponseMessage.Headers.GetValues("Upload-Offset").Single(), CultureInfo.InvariantCulture);
    }

    public static async Task<long> HeadOffsetAsync(HttpClient httpClient, string location)
    {
        using var httpRequestMessage = TusRequest(HttpMethod.Head, location);
        using var httpResponseMessage = await httpClient.SendAsync(httpRequestMessage);
        return long.Parse(httpResponseMessage.Headers.GetValues("Upload-Offset").Single(), CultureInfo.InvariantCulture);
    }

    public static async Task<NodeResponse[]> GetRootChildrenAsync(HttpClient httpClient)
    {
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");
        return (await httpClient.GetFromJsonAsync<NodeResponse[]>($"/api/ebyte.fily.files/folders/{root!.Id}/children"))!;
    }

    public static async Task<NodeResponse> CreateFolderInRootAsync(HttpClient httpClient, string name)
    {
        var root = await httpClient.GetFromJsonAsync<NodeResponse>("/api/ebyte.fily.files/folders/root");
        using var httpResponseMessage = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{root!.Id}/children", new { name });
        Assert.Equal(HttpStatusCode.Created, httpResponseMessage.StatusCode);
        return (await httpResponseMessage.Content.ReadFromJsonAsync<NodeResponse>())!;
    }

    public static async Task<NodeResponse> CreateFolderAsync(HttpClient httpClient, Guid parentId, string name)
    {
        using var httpResponseMessage = await httpClient.PostAsJsonAsync($"/api/ebyte.fily.files/folders/{parentId}/children", new { name });
        Assert.Equal(HttpStatusCode.Created, httpResponseMessage.StatusCode);
        return (await httpResponseMessage.Content.ReadFromJsonAsync<NodeResponse>())!;
    }
}
