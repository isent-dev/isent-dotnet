using System.Text;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>
/// The base of every object the API returns. <see cref="Response"/> carries the status and headers of the call that
/// returned it; it takes no part in equality or <c>ToString()</c>.
/// </summary>
public abstract record IsentModel
{
    /// <summary>
    /// The response this object came in (status, headers, rate limit, idempotent replay); null for objects nested in
    /// another, such as the items of a list.
    /// </summary>
    [JsonIgnore]
    public IsentResponse? Response { get; internal set; }

    /// <inheritdoc />
    public virtual bool Equals(IsentModel? other) => other is not null && EqualityContract == other.EqualityContract;

    /// <inheritdoc />
    public override int GetHashCode() => EqualityContract.GetHashCode();

    /// <summary>Writes the members for <c>ToString()</c>; the base has none to print.</summary>
    /// <param name="builder">The output.</param>
    /// <returns>Whether anything was written.</returns>
    protected virtual bool PrintMembers(StringBuilder builder) => false;
}
