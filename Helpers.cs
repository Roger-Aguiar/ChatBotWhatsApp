public class Helpers
{
    // ===== Helpers =====
    public bool VerifySignature(string appSecret, string signatureHeader, string payload)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256="))
            return false;

        var supplied = signatureHeader["sha256=".Length..];
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();

        // comparação em tempo constante
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(supplied));
    }
    public async Task SendTextAsync(IHttpClientFactory httpFactory, string token, string phoneNumberId, string to, string text)
    {
        var client = httpFactory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/v21.0/{phoneNumberId}/messages");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(new
        {
            messaging_product = "whatsapp",
            to,
            type = "text",
            text = new { body = text }
        });
        var res = await client.SendAsync(req);
        res.EnsureSuccessStatusCode();
    }

    public async Task SendMenuAsync(IHttpClientFactory httpFactory, string token, string phoneNumberId, string to)
    {
        var client = httpFactory.CreateClient();
        var req = new HttpRequestMessage(HttpMethod.Post, $"https://graph.facebook.com/v21.0/{phoneNumberId}/messages");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(new
        {
            messaging_product = "whatsapp",
            to,
            type = "interactive",
            interactive = new
            {
                type = "button",
                body = new { text = @"Olá! 👋 Sou o assistente virtual do Roger Aguiar, o alfaiate dos elegantes! ✂️ 
                Vou conduzir seu atendimento! *Importante*: Não consigo ouvir áudios e nem ligação! Escolha uma das opções abaixo: " },
                action = new
                {
                    buttons = new[]
                    {
                        new { type = "reply", reply = new { id = "tailoringByMeasurement",  title = "1) Confecção de roupa sob medida" } },
                        new { type = "reply", reply = new { id = "fixing",     title = "2) Ajuste de roupas" } },
                        new { type = "reply", reply = new { id = "knowingMyJob",  title = "3) Atendimento presencial para conhecer nosso trabalho" } }
                    }
                }
            }
        });
        var res = await client.SendAsync(req);
        res.EnsureSuccessStatusCode();
    }

}