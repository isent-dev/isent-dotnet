// The live smoke test: sends one email with an is_test_ key and reads it back, with this SDK.
//
//   export ISENT_API_KEY=is_test_... ISENT_SMOKE_FROM="Smoke <smoke@your-verified-domain>"
//   dotnet run --project examples/Smoke
//
// Sends one email, replays the send with the same Idempotency-Key, then reads the email back. Exits non-zero on any
// failure; skips (exit 0) when ISENT_API_KEY is not set. Only is_test_ keys are accepted. ISENT_BASE_URL points it at
// another API; with ISENT_SMOKE_MOCK=1 (a mock such as Prism, which answers with example data) it checks only that
// every call succeeds.
using System;
#if !SMOKE_MAILBOX_ONLY
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Isent;

try
{
    var key = Environment.GetEnvironmentVariable("ISENT_API_KEY");
    if (string.IsNullOrEmpty(key))
    {
        Console.WriteLine("smoke: ISENT_API_KEY is not set; skipping the live smoke test.");
        return 0;
    }

    if (!key.StartsWith("is_test_", StringComparison.Ordinal))
    {
        return Fail("ISENT_API_KEY must be an is_test_ key; the smoke test never uses live keys.");
    }

    var from = Environment.GetEnvironmentVariable("ISENT_SMOKE_FROM");
    if (string.IsNullOrEmpty(from))
    {
        return Fail("ISENT_SMOKE_FROM is not set: a sender on a verified domain, e.g. Smoke <smoke@mail.example.com>.");
    }

    var to = Environment.GetEnvironmentVariable("ISENT_SMOKE_TO");
    if (string.IsNullOrEmpty(to))
    {
        to = from;
    }

    var mock = Environment.GetEnvironmentVariable("ISENT_SMOKE_MOCK") == "1";
    var stamp = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
    var subject = $"isent SDK smoke {stamp}";
    var request = new SendEmailRequest
    {
        From = from,
        To = to,
        Subject = subject,
        Text = $"Sent by the isent .NET SDK smoke test at {stamp}.",
        Tags = new[] { new EmailTag("source", "sdk-smoke") },
    };
    var options = new RequestOptions { IdempotencyKey = $"smoke-dotnet-{stamp}" };

    using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    using var isent = new IsentClient(key);

    var sent = await isent.Emails.SendAsync(request, options, cancel.Token);
    if (string.IsNullOrEmpty(sent.Id))
    {
        return Fail("emails.send returned no id.");
    }

    Console.WriteLine("smoke: sent email");

    var replay = await isent.Emails.SendAsync(request, options, cancel.Token);
    if (!mock && replay.Id != sent.Id)
    {
        return Fail("the replay returned a different email id.");
    }

    if (!mock && replay.Response?.IdempotentReplayed != true)
    {
        return Fail("the replay did not answer idempotent-replayed: true.");
    }

    Console.WriteLine("smoke: replay returned the same email");

    EmailDetail? email = null;
    for (var attempt = 0; email is null; attempt++)
    {
        try
        {
            email = await isent.Emails.GetAsync(sent.Id, cancel.Token);
        }
        catch (IsentException e) when (e.Name == "not_found" && attempt < 9)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), cancel.Token);
        }
    }

    if (!mock && email.Id != sent.Id)
    {
        return Fail("emails.get returned a different email id.");
    }

    if (!mock && email.Subject != subject)
    {
        return Fail("emails.get returned a different subject.");
    }

    if (!mock && !SmokeMailbox.HasExpectedRecipient(email.To, to))
    {
        return Fail("emails.get did not include the expected recipient.");
    }

    Console.WriteLine("smoke: read back email");
    Console.WriteLine("smoke: ok");
    return 0;
}
catch (Exception)
{
    return Fail("smoke API call failed.");
}

static int Fail(string message)
{
    Console.Error.WriteLine($"smoke: FAIL {message}");
    return 1;
}
#endif

internal static class SmokeMailbox
{
    internal static bool HasExpectedRecipient(System.Collections.Generic.IReadOnlyList<string?>? recipients, string? to)
    {
        var expectedMailbox = Extract(to);
        if (expectedMailbox.Length == 0 || recipients is null || recipients.Count == 0)
        {
            return false;
        }

        var matched = false;
        for (var i = 0; i < recipients.Count; i++)
        {
            var addr = recipients[i];
            if (addr is null)
            {
                return false;
            }

            var parsed = Extract(addr);
            if (parsed.Length == 0)
            {
                return false;
            }

            if (string.Equals(parsed, expectedMailbox, StringComparison.Ordinal))
            {
                matched = true;
            }
        }

        return matched;
    }

    private static string? UnfoldFws(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var sb = new System.Text.StringBuilder();
        var escaped = false;
        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            if (ch == '\r')
            {
                if (escaped || i + 2 >= raw.Length || raw[i + 1] != '\n' || raw[i + 2] is not (' ' or '\t'))
                {
                    return null;
                }

                i++;
                continue;
            }

            if (ch == '\n' || (ch < 0x20 && ch != '\t') || ch >= 0x7f)
            {
                return null;
            }

            sb.Append(ch);
            escaped = !escaped && ch == '\\';
        }

        return sb.ToString();
    }

    internal static string Extract(string? raw)
    {
        var unfolded = UnfoldFws(raw);
        if (unfolded is null)
        {
            return string.Empty;
        }

        var trimmed = StripComments(unfolded);
        if (string.IsNullOrEmpty(trimmed))
        {
            return string.Empty;
        }

        var inQuotes = false;
        var inLiteral = false;
        var openIdx = -1;
        var openCount = 0;
        var closeIdx = -1;
        var closeCount = 0;
        for (var i = 0; i < trimmed.Length; i++)
        {
            var ch = trimmed[i];
            if (inQuotes)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }

                continue;
            }

            if (inLiteral)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == ']')
                {
                    inLiteral = false;
                }

                continue;
            }

            if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == '[')
            {
                inLiteral = true;
            }
            else if (ch == ';' || (ch == ',' && openCount <= closeCount))
            {
                return string.Empty;
            }
            else if (ch == '<')
            {
                openIdx = i;
                openCount++;
            }
            else if (ch == '>')
            {
                closeIdx = i;
                closeCount++;
            }
        }

        var addrSpec = trimmed;
        if (openCount == 1 && closeCount == 1 && closeIdx == trimmed.Length - 1 && openIdx < closeIdx - 1)
        {
            var display = trimmed[..openIdx].Trim(' ', '\t');
            if (display.Length > 0)
            {
                var dq = false;
                var sawWord = false;
                for (var i = 0; i < display.Length; i++)
                {
                    var ch = display[i];
                    if (dq)
                    {
                        if (ch == '\\')
                        {
                            i++;
                        }
                        else if (ch == '"')
                        {
                            dq = false;
                        }
                    }
                    else if (ch == '"')
                    {
                        dq = true;
                        sawWord = true;
                    }
                    else if (IsAtext(ch))
                    {
                        sawWord = true;
                    }
                    else if (ch == '.')
                    {
                        if (!sawWord)
                        {
                            return string.Empty;
                        }
                    }
                    else if (ch is not (' ' or '\t'))
                    {
                        return string.Empty;
                    }
                }

                if (!sawWord)
                {
                    return string.Empty;
                }
            }

            addrSpec = StripObsRoute(trimmed[(openIdx + 1)..closeIdx]);
        }
        else if (openCount != 0 || closeCount != 0)
        {
            return string.Empty;
        }

        var atIdx = -1;
        var atCount = 0;
        var q = false;
        var lit = false;
        for (var i = 0; i < addrSpec.Length; i++)
        {
            var ch = addrSpec[i];
            if (q)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == '"')
                {
                    q = false;
                }
            }
            else if (lit)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == ']')
                {
                    lit = false;
                }
            }
            else if (ch == '"')
            {
                q = true;
            }
            else if (ch == '[')
            {
                lit = true;
            }
            else if (ch is ',' or ';')
            {
                return string.Empty;
            }
            else if (ch == '@')
            {
                atIdx = i;
                atCount++;
            }
        }

        if (atCount != 1)
        {
            return string.Empty;
        }

        var local = addrSpec[..atIdx].Trim(' ', '\t');
        var domain = addrSpec[(atIdx + 1)..].Trim(' ', '\t');
        if (local.Length == 0 || domain.Length == 0)
        {
            return string.Empty;
        }

        var domainVal = NormalizeDomain(domain);
        if (domainVal is null)
        {
            return string.Empty;
        }

        var localVal = NormalizeLocalPart(local);
        if (localVal is null)
        {
            return string.Empty;
        }

#pragma warning disable CA1308
        return $"{localVal.ToLowerInvariant()}@{domainVal.ToLowerInvariant()}";
#pragma warning restore CA1308
    }

    private static string StripObsRoute(string angleInner)
    {
        var i = 0;
        while (i < angleInner.Length && angleInner[i] is ' ' or '\t' or ',')
        {
            i++;
        }

        if (i >= angleInner.Length || angleInner[i] != '@')
        {
            return angleInner;
        }

        var inQuotes = false;
        var inLit = false;
        var colonIdx = -1;
        for (var j = i; j < angleInner.Length; j++)
        {
            var ch = angleInner[j];
            if (inQuotes)
            {
                if (ch == '\\')
                {
                    j++;
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }
            }
            else if (inLit)
            {
                if (ch == '\\')
                {
                    j++;
                }
                else if (ch == ']')
                {
                    inLit = false;
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == '[')
            {
                inLit = true;
            }
            else if (ch == ':')
            {
                colonIdx = j;
                break;
            }
        }

        if (colonIdx < 0)
        {
            return string.Empty;
        }

        var routeBody = angleInner[..colonIdx];
        var hops = new System.Collections.Generic.List<string>();
        var start = 0;
        inLit = false;
        for (var k = 0; k < routeBody.Length; k++)
        {
            var ch = routeBody[k];
            if (inLit)
            {
                if (ch == '\\')
                {
                    k++;
                }
                else if (ch == ']')
                {
                    inLit = false;
                }
            }
            else if (ch == '[')
            {
                inLit = true;
            }
            else if (ch == ',')
            {
                hops.Add(routeBody[start..k]);
                start = k + 1;
            }
        }

        if (inLit)
        {
            return string.Empty;
        }

        hops.Add(routeBody[start..]);
        var sawHop = false;
        foreach (var rawHop in hops)
        {
            var hop = rawHop.Trim(' ', '\t');
            if (hop.Length == 0)
            {
                continue;
            }

            if (!hop.StartsWith('@') || NormalizeDomain(hop[1..].Trim(' ', '\t')) is null)
            {
                return string.Empty;
            }

            sawHop = true;
        }

        return sawHop ? angleInner[(colonIdx + 1)..] : string.Empty;
    }

    private static string? NormalizeLocalPart(string local)
    {
        var rawWords = new System.Collections.Generic.List<string>();
        var inQuotes = false;
        var segStart = 0;
        for (var i = 0; i < local.Length; i++)
        {
            var ch = local[i];
            if (inQuotes)
            {
                if (ch == '\\')
                {
                    if (i + 1 >= local.Length)
                    {
                        return null;
                    }

                    i++;
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }
            }
            else if (ch == '"')
            {
                inQuotes = true;
            }
            else if (ch == '.')
            {
                rawWords.Add(local[segStart..i]);
                segStart = i + 1;
            }
        }

        if (inQuotes)
        {
            return null;
        }

        rawWords.Add(local[segStart..]);
        var sb = new System.Text.StringBuilder();
        for (var w = 0; w < rawWords.Count; w++)
        {
            var word = rawWords[w].Trim(' ', '\t');
            if (word.Length == 0)
            {
                return null;
            }

            if (w > 0)
            {
                sb.Append('.');
            }

            if (word.Length >= 2 && word[0] == '"' && word[^1] == '"')
            {
                for (var i = 1; i < word.Length - 1; i++)
                {
                    var ch = word[i];
                    if (ch == '"')
                    {
                        return null;
                    }

                    if (ch == '\\')
                    {
                        if (i + 1 >= word.Length - 1)
                        {
                            return null;
                        }

                        sb.Append(word[++i]);
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
            }
            else
            {
                for (var i = 0; i < word.Length; i++)
                {
                    if (!IsAtext(word[i]))
                    {
                        return null;
                    }
                }

                sb.Append(word);
            }
        }

        return sb.ToString();
    }

    private static bool IsAtext(char ch) =>
        (ch >= 'A' && ch <= 'Z')
        || (ch >= 'a' && ch <= 'z')
        || (ch >= '0' && ch <= '9')
        || "!#$%&'*+/=?^_`{|}~-".Contains(ch, StringComparison.Ordinal);

    private static string? StripComments(string raw)
    {
        var depth = 0;
        var inQuotes = false;
        var inLiteral = false;
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            if (depth > 0)
            {
                if (ch == '\\')
                {
                    if (i + 1 >= raw.Length)
                    {
                        return null;
                    }

                    i++;
                }
                else if (ch == '(')
                {
                    depth++;
                }
                else if (ch == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        sb.Append(' ');
                    }
                }
            }
            else if (inQuotes)
            {
                sb.Append(ch);
                if (ch == '\\')
                {
                    if (i + 1 >= raw.Length)
                    {
                        return null;
                    }

                    sb.Append(raw[++i]);
                }
                else if (ch == '"')
                {
                    inQuotes = false;
                }
            }
            else if (inLiteral)
            {
                if (ch == '[')
                {
                    return null;
                }

                sb.Append(ch);
                if (ch == '\\')
                {
                    if (i + 1 >= raw.Length)
                    {
                        return null;
                    }

                    sb.Append(raw[++i]);
                }
                else if (ch == ']')
                {
                    inLiteral = false;
                }
            }
            else if (ch == '(')
            {
                depth = 1;
            }
            else if (ch is ')' or ']')
            {
                return null;
            }
            else
            {
                if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == '[')
                {
                    inLiteral = true;
                }

                sb.Append(ch);
            }
        }

        return depth == 0 && !inQuotes && !inLiteral ? sb.ToString().Trim(' ', '\t') : null;
    }

    private static string? NormalizeDomain(string domain)
    {
        if (domain.Length >= 3 && domain[0] == '[' && domain[^1] == ']')
        {
            var sb = new System.Text.StringBuilder();
            for (var i = 1; i < domain.Length - 1; i++)
            {
                var ch = domain[i];
                if (ch is '[' or ']')
                {
                    return null;
                }

                if (ch == '\\')
                {
                    if (i + 1 >= domain.Length - 1)
                    {
                        return null;
                    }

                    var esc = domain[++i];
                    if (esc != '\t' && esc is < (char)0x20 or > (char)0x7e)
                    {
                        return null;
                    }

                    if (esc is ' ' or '\t' or '[' or ']' or '\\')
                    {
                        sb.Append('\\');
                    }

                    sb.Append(esc);
                }
                else if (ch is not (' ' or '\t'))
                {
                    if (ch is < (char)0x21 or > (char)0x7e)
                    {
                        return null;
                    }

                    sb.Append(ch);
                }
            }

            return sb.Length == 0 ? null : $"[{sb}]";
        }

        if (domain.Length == 0 || domain[0] == '.' || domain[^1] == '.')
        {
            return null;
        }

        var compactDomain = new System.Text.StringBuilder();
        foreach (var rawLabel in domain.Split('.'))
        {
            var label = rawLabel.Trim(' ', '\t');
            if (label.Length == 0 || label[0] == '-' || label[^1] == '-')
            {
                return null;
            }

            for (var i = 0; i < label.Length; i++)
            {
                var c = label[i];
                if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                {
                    return null;
                }
            }

            if (compactDomain.Length > 0)
            {
                compactDomain.Append('.');
            }

            compactDomain.Append(label);
        }

        return compactDomain.ToString();
    }
}
