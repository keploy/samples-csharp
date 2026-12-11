# Orders: an ASP.NET Core HTTPS app that calls an HTTPS API

A small ASP.NET Core 8 app to record and replay on your own machine with [Keploy](https://keploy.io). It uses TLS in both directions:

- **Incoming:** it serves HTTPS on `https://localhost:8443`, with a development certificate you make yourself.
- **Outgoing:** it prices each order with today's exchange rate, which it fetches over HTTPS with .NET's `HttpClient`.

You record three requests, then replay them without the exchange-rate API. You never install or trust a Keploy certificate.

> [!NOTE]
> This walkthrough is for local testing. To record production traffic, use Keploy's [live recording agents](https://keploy.io/docs/traffic-replay/quickstart/kubernetes/) (k8s-proxy), which come with complete orchestration.

The steps are for Windows 10 (version 1809 or later), Windows 11, or Windows Server 2019 or later (64-bit x64), in an ordinary PowerShell window.

## Before you start

- [Keploy for Windows](https://keploy.io/docs/installation/windows-installation/) (3.13.0 or later)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), with `dotnet` on your `Path`

Then get the app:

```powershell
git clone https://github.com/keploy/samples-csharp.git
cd samples-csharp\aspnet-https-orders
```

## 1. Make the app's certificate

This is the app's own development certificate (no Administrator and no `--trust` needed):

```powershell
dotnet dev-certs https -ep orders-dev.pfx -p changeit
```

Export its certificate and key in PEM format too (`orders-dev.pem` and the unencrypted private key `orders-dev.key`, both gitignored). `curl.exe` uses `orders-dev.pem` in step 3 to verify that it is talking to your app:

```powershell
dotnet dev-certs https -ep orders-dev.pem --format Pem --no-password
```

## 2. Build the app

```powershell
dotnet build -c Release --nologo
```

## 3. Record

Start the app through Keploy. (`--disableAutoReplay` is there because you replay the recording yourself in step 4.)

```powershell
keploy record -c "dotnet bin\Release\net8.0\Orders.dll" --windows-schannel-capture --disableAutoReplay
```

The first time, Keploy opens your browser to sign in. Once the app says `Now listening on: https://localhost:8443` and `Application started`, place two orders and read one back from a second PowerShell window in the same folder:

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
keploy test -c "dotnet bin\Release\net8.0\Orders.dll" --delay 10
```

Keploy starts the app, sends it the recorded requests over HTTPS, and answers its calls to the exchange-rate API from the recording. Because Keploy verifies through Windows that the connection belongs to the app it launched, you don't need `--app-ca` for apps Keploy starts (pass `--app-ca orders-dev.pem` only when replaying against an already-running HTTPS app Keploy didn't start).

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

- `Program.cs` wires Kestrel's HTTPS endpoint (`appsettings.json`) and registers the typed `HttpClient` for `ExchangeRates`.
- `OrderController.cs` exposes `POST /orders` and `GET /orders/{id}` in memory.
- `ExchangeRates.cs` fetches `GET /v6/latest/USD` from `https://open.er-api.com` over HTTPS using .NET's `HttpClient`.
- `requests/` holds the two JSON bodies sent in step 3.
