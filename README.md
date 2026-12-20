# CDNsun CDN API client for .NET

A .NET client for the CDNsun CDN API.

## Requirements

.NET 10 SDK or later. No external dependencies are required.

## Installation

Clone this repository next to your application and run the following command from your application's project directory:

```bash
dotnet reference add ../cdn-api-client-dotnet/CDNsun.csproj
```

## Authentication

Set `CDNSUN_USERNAME` and `CDNSUN_PASSWORD` to your [CDN API credentials](https://cdnsun.com/knowledgebase/api/creating-and-accessing-a-cdn-api), not your dashboard login.

## Usage

Call `GetAsync`, `PostAsync`, `PutAsync` or `DeleteAsync` with a relative path and optional data. Each call returns the complete JSON response as a `JsonElement` when awaited.

### Get CDN service reports

```csharp
using System;
using CDNsun;

var client = new CdnApiClient(
    Environment.GetEnvironmentVariable("CDNSUN_USERNAME")!,
    Environment.GetEnvironmentVariable("CDNSUN_PASSWORD")!);

var report = await client.GetAsync("cdns/123/reports", new { type = "GB", period = "24h" });
Console.WriteLine(report);
```

Replace `123` with your CDN service ID.

### Purge CDN service content

Use the same client to remove files from the CDN cache:

```csharp
var response = await client.PostAsync("cdns/123/purge", new
{
    purge_paths = new[] { "/images/image1.jpg", "/images/image2.jpg" }
});
```

## Error handling

The client throws an exception if the request fails. `CdnApiClient.ApiException` provides the error message (`Message`), HTTP status code (`StatusCode`) and JSON response body (`Body`), if available.

```csharp
try
{
    var service = await client.GetAsync("cdns/123");
    Console.WriteLine(service);
}
catch (CdnApiClient.ApiException ex)
{
    Console.Error.WriteLine($"HTTP {(int)ex.StatusCode}: {ex.Message}");
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
}
```

## API documentation

[CDNsun CDN API documentation](https://cdnsun.com/knowledgebase/api/documentation)
