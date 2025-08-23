var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
builder.Services.AddMemoryCache();
var app = builder.Build();
var helper = new Helpers();

var cfg = app.Configuration.GetSection("WhatsApp");
string PHONE_NUMBER_ID = cfg["PhoneNumberId"]!;
string ACCESS_TOKEN    = cfg["Token"]!;
string VERIFY_TOKEN    = cfg["VerifyToken"]!;
string APP_SECRET      = cfg["AppSecret"]!;

// 1) Verificação do webhook (Meta chama com GET e hub.challenge)
app.MapGet("/webhook", (HttpRequest req) =>
{
    var mode      = req.Query["hub.mode"].ToString();
    var challenge = req.Query["hub.challenge"].ToString();
    var token     = req.Query["hub.verify_token"].ToString();

    if (mode == "subscribe" && token == VERIFY_TOKEN)
        return Results.Text(challenge, "text/plain");
    return Results.Unauthorized();
});

// 2) Recebimento de mensagens (POST)
app.MapPost("/webhook", async (HttpContext ctx, IHttpClientFactory httpFactory, IMemoryCache cache) =>
{
    // (opcional forte) Validar a assinatura X-Hub-Signature-256
    ctx.Request.EnableBuffering();
    using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8, leaveOpen: true);
    var rawBody = await reader.ReadToEndAsync();
    ctx.Request.Body.Position = 0;

    var signatureHeader = ctx.Request.Headers["X-Hub-Signature-256"].ToString();
    if (!helper.VerifySignature(APP_SECRET, signatureHeader, rawBody))
        return Results.Unauthorized();

    using var doc = JsonDocument.Parse(rawBody);
    var root = doc.RootElement;

    if (root.TryGetProperty("entry", out var entryArr)
        && entryArr.GetArrayLength() > 0
        && entryArr[0].TryGetProperty("changes", out var changesArr)
        && changesArr.GetArrayLength() > 0)
    {
        var value = changesArr[0].GetProperty("value");

        // Só processa se for uma mensagem recebida
        if (value.TryGetProperty("messages", out var messagesArr) && messagesArr.GetArrayLength() > 0)
        {
            var msg = messagesArr[0];
            var from = msg.GetProperty("from").GetString()!; // ex: "55XXXXXXXXXXX"

            string? userInput = null;

            // Texto digitado
            if (msg.TryGetProperty("text", out var textObj))
                userInput = textObj.GetProperty("body").GetString();

            // Ou resposta de botão/lista (interactive)
            if (msg.TryGetProperty("interactive", out var interactive))
            {
                if (interactive.TryGetProperty("button_reply", out var br))
                    userInput = br.GetProperty("id").GetString();
                else if (interactive.TryGetProperty("list_reply", out var lr))
                    userInput = lr.GetProperty("id").GetString();
            }

            var stateKey = $"state:{from}";
            var state = cache.Get<string>(stateKey) ?? "menu";

            if (state == "menu")
            {
                await helper.SendMenuAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from);
                cache.Set(stateKey, "awaiting_option", TimeSpan.FromHours(2));
            }
            else
            {
                switch ((userInput ?? "").Trim().ToLowerInvariant())
                {
                    case "orcamento":
                    case "1":
                        await helper.SendTextAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from,
                            "Perfeito! Me envie alguns detalhes (ex.: produto/serviço de interesse, prazo e orçamento estimado).");
                        break;

                    case "status":
                    case "2":
                        await helper.SendTextAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from,
                            "Informe seu número de pedido ou CPF/CNPJ para eu localizar o andamento.");
                        break;

                    case "atendente":
                    case "3":
                        await helper.SendTextAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from,
                            "Certo! Vou te encaminhar para um atendente humano. Aguarde um instante.");
                        break;

                    default:
                        await helper.SendTextAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from,
                            "Não entendi. Por favor, escolha uma opção:");
                        await helper.SendMenuAsync(httpFactory, ACCESS_TOKEN, PHONE_NUMBER_ID, from);
                        break;
                }

                // Mantém no mesmo estado até usuário encerrar
                cache.Set(stateKey, "awaiting_option", TimeSpan.FromHours(2));
            }
        }
    }

    return Results.Ok();
});

app.Run();

