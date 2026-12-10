using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Isent.Internal;

namespace Isent;

/// <summary>
/// One or more email addresses (<c>to</c>, <c>cc</c>, <c>bcc</c>, <c>reply_to</c>), always sent as a JSON array.
/// Assign a string for one address or a collection for several:
/// <code>
/// To = "amira@example.com",
/// Cc = ["zoe@example.com", "Sam &lt;sam@example.com&gt;"],
/// </code>
/// </summary>
[JsonConverter(typeof(AddressListJsonConverter))]
public sealed class AddressList : IReadOnlyList<string>
{
    private readonly List<string> _addresses;

    /// <summary>An empty list; add addresses with <see cref="Add"/>.</summary>
    public AddressList()
    {
        _addresses = new List<string>();
    }

    /// <summary>Several addresses.</summary>
    /// <param name="addresses">The addresses.</param>
    public AddressList(IEnumerable<string> addresses)
    {
        _addresses = new List<string>(addresses ?? throw new ArgumentNullException(nameof(addresses)));
    }

    private AddressList(string address)
    {
        _addresses = new List<string> { address ?? throw new ArgumentNullException(nameof(address)) };
    }

    /// <inheritdoc />
    public int Count => _addresses.Count;

    /// <inheritdoc />
    public string this[int index] => _addresses[index];

    /// <summary>One address.</summary>
    /// <param name="address">The address, such as <c>amira@example.com</c> or <c>Amira &lt;amira@example.com&gt;</c>.</param>
    public static implicit operator AddressList(string address) => FromAddress(address);

    /// <summary>Several addresses.</summary>
    /// <param name="addresses">The addresses.</param>
    public static implicit operator AddressList(string[] addresses) => FromAddresses(addresses);

    /// <summary>Several addresses.</summary>
    /// <param name="addresses">The addresses.</param>
    public static implicit operator AddressList(List<string> addresses) => FromAddresses(addresses);

    /// <summary>One address.</summary>
    /// <param name="address">The address.</param>
    /// <returns>The list.</returns>
    public static AddressList FromAddress(string address) => new(address);

    /// <summary>Several addresses.</summary>
    /// <param name="addresses">The addresses.</param>
    /// <returns>The list.</returns>
    public static AddressList FromAddresses(IEnumerable<string> addresses) => new(addresses);

    /// <summary>Adds an address.</summary>
    /// <param name="address">The address.</param>
    public void Add(string address)
    {
        _addresses.Add(address ?? throw new ArgumentNullException(nameof(address)));
    }

    /// <inheritdoc />
    public IEnumerator<string> GetEnumerator() => _addresses.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    public override string ToString() => string.Join(", ", _addresses);
}
