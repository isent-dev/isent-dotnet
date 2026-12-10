using System;
using System.IO;
using System.Text.Json;

namespace Isent.Tests;

public sealed class SmokeMailboxTests
{
    [Fact]
    public void SmokeMailboxConformanceVectors()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "contract", "smoke-mailbox-vectors.json")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tests", "contract", "smoke-mailbox-vectors.json")));
        var count = 0;
        foreach (var entry in doc.RootElement.EnumerateArray())
        {
            var input = entry.GetProperty("input").GetString() ?? string.Empty;
            var expected = entry.GetProperty("expected").GetString() ?? string.Empty;
            Assert.Equal(expected, SmokeMailbox.Extract(input));
            count++;
        }

        Assert.True(count >= 25);
        using var listDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tests", "contract", "smoke-recipient-list-vectors.json")));
        var listCount = 0;
        foreach (var entry in listDoc.RootElement.EnumerateArray())
        {
            var recipients = new System.Collections.Generic.List<string?>();
            foreach (var r in entry.GetProperty("recipients").EnumerateArray())
            {
                recipients.Add(r.GetString());
            }

            var to = entry.GetProperty("to").GetString();
            var expected = entry.GetProperty("expected").GetBoolean();
            Assert.Equal(expected, SmokeMailbox.HasExpectedRecipient(recipients, to));
            listCount++;
        }

        Assert.True(listCount >= 10);
        Assert.False(SmokeMailbox.HasExpectedRecipient(new string?[] { "smoke@example.com", null }, "smoke@example.com"));
        Assert.False(SmokeMailbox.HasExpectedRecipient(new string?[] { null, "smoke@example.com" }, "smoke@example.com"));
        Assert.False(SmokeMailbox.HasExpectedRecipient(new string?[] { "smoke@example.com", "\"\uD800\"@example.com" }, "smoke@example.com"));
        Assert.False(SmokeMailbox.HasExpectedRecipient(new string?[] { "\"\uD800\"@example.com", "smoke@example.com" }, "smoke@example.com"));
    }
}
