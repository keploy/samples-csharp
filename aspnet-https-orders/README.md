# Orders: an ASP.NET Core HTTPS app that calls an HTTPS API

A small ASP.NET Core 8 app to record and replay on your own machine with [Keploy](https://keploy.io). It uses TLS in both directions:

- **Incoming:** it serves HTTPS on `https://localhost:8443`, with a development certificate you make yourself.
- **Outgoing:** it prices each order with today's exchange rate, which it fetches over HTTPS with .NET's `HttpClient`.

You record three requests passively (no proxy redirection, no certificate added to Windows), then replay them without the exchange-rate API. You never install or trust a Keploy certificate.

> [!NOTE]
> This walkthrough is for local testing. To record production traffic, use Keploy's [live recording agents](https://keploy.io/docs/traffic-replay/quickstart/kubernetes/) (k8s-proxy), which come with complete orchestration.

The steps are for Windows 10 (version 1809 or later), Windows 11, or Windows Server 2019 or later (64-bit x64), in an ordinary PowerShell window.

## Before you start

- [Keploy for Windows](https://keploy.io/docs/installation/windows-installation/) (3.13.1 or later)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), with `dotnet` on your `Path`

Then get the app:

```powershell
git clone https://github.com/keploy/samples-csharp.git
cd samples-csharp\aspnet-https-orders
```

## 1. Make the app's certificate

Export a development certificate for `localhost` (no Administrator and no `--trust` needed):

```powershell
dotnet dev-certs https -ep orders-dev.pfx -p changeit
```

Export its public certificate from `orders-dev.pfx` in PEM format (`orders-dev.pem`, gitignored). `curl.exe` uses `orders-dev.pem` in step 3 to verify that it is talking to your app:

```powershell
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2("$PWD\orders-dev.pfx", "changeit")
"-----BEGIN CERTIFICATE-----`r`n$([Convert]::ToBase64String($cert.RawData, 'InsertLineBreaks'))`r`n-----END CERTIFICATE-----" | Set-Content -Encoding Ascii orders-dev.pem
```

## 2. Build the app

```powershell
dotnet build -c Release --nologo
```

## 3. Record

Start the app through Keploy. (`--disableAutoReplay` is there because you replay the recording yourself in step 4.)

```powershell
keploy record -c "dotnet bin\Release\net8.0\Orders.dll" --disableAutoReplay
```

The first time, Keploy opens your browser to sign in (in a headless or SSH shell, use `--manual-login` or `KEPLOY_API_KEY`; in CI, set `KEPLOY_API_KEY` — see [Windows installation](https://keploy.io/docs/installation/windows-installation/)). Once the app says `Now listening on: https://localhost:8443` and `Application started`, place two orders and read one back from a second PowerShell window in the same folder:

```powershell
curl.exe --cacert orders-dev.pem https://localhost:8443/orders -H "Content-Type: application/json" -d "@requests/keyboard-eur.json"
curl.exe --cacert orders-dev.pem https://localhost:8443/orders -H "Content-Type: application/json" -d "@requests/monitor-gbp.json"
curl.exe --cacert orders-dev.pem https://localhost:8443/orders/1
```

You'll see each order in the answers, at today's rates:

```json
{"id":1,"item":"keyboard","quantity":2,"totalUsd":98.00,"currency":"EUR","rate":0.925379,"total":90.69}
{"id":2,"item":"monitor","quantity":1,"totalUsd":189.00,"currency":"GBP","rate":0.770878,"total":145.70}
{"id":1,"item":"keyboard","quantity":2,"totalUsd":98.00,"currency":"EUR","rate":0.925379,"total":90.69}
```

`curl.exe` trusts only the certificate you made in step 1, so each answer came over your app's own TLS. Keploy logs each request as it becomes a test:

```text
🟠 Keploy has captured test cases for the user's application.  {..., "testcase name": "post-orders-1"}
🟠 Keploy has captured test cases for the user's application.  {..., "testcase name": "post-orders-2"}
🟠 Keploy has captured test cases for the user's application.  {..., "testcase name": "get-orders-by-id-1"}
```

Press **Ctrl+C** in the first window to stop recording. Keploy forwards Ctrl+C directly to the app inside its own pseudo console so Kestrel shuts down cleanly. You now have:

```text
keploy\test-set-0\
    tests\post-orders-1.yaml         the requests to your app, and its answers
    tests\post-orders-2.yaml
    tests\get-orders-by-id-1.yaml
    mocks.yaml                       the calls your app made to the exchange-rate API
```

## 4. Replay

```powershell
keploy test -c "dotnet bin\Release\net8.0\Orders.dll"
```

Keploy starts the app, sends it the recorded requests over HTTPS, and answers its calls to the exchange-rate API from the recording. Keploy verifies through Windows that the HTTPS connection belongs to the app it launched and trusts its certificate automatically.

```text
Testrun passed for testcase with id: "post-orders-1"
Testrun passed for testcase with id: "post-orders-2"
Testrun passed for testcase with id: "get-orders-by-id-1"

  TESTRUN SUMMARY. For test-set: "test-set-0"
        Total tests:        3
        Total test passed:  3
        Total test failed:  0
```

### See it pass with the API cut off

To be sure nothing reaches the real API, block it and replay again. From a PowerShell window opened as Administrator:

```powershell
New-NetFirewallRule -DisplayName "Block the rates API" -Direction Outbound -Action Block -RemoteAddress (Resolve-DnsName open.er-api.com).IPAddress
```

Run the `keploy test` command again: the same three tests pass. Remove the block when you're done:

```powershell
Remove-NetFirewallRule -DisplayName "Block the rates API"
```

## What's in the app

- `Program.cs` registers the typed `HttpClient` for `ExchangeRates`, controllers, and `ProblemDetails` (Kestrel reads its HTTPS endpoint from `appsettings.json`).
- `OrderController.cs` exposes `POST /orders` and `GET /orders/{id}` in memory.
- `ExchangeRates.cs` fetches `GET /v6/latest/USD` from `https://open.er-api.com` over HTTPS using .NET's `HttpClient`.
- `requests/` holds the two JSON bodies sent in step 3.

---

Exchange rates: [Rates By Exchange Rate API](https://www.exchangerate-api.com).
