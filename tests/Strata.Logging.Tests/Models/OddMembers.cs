namespace Strata.Logging.Tests.Models;

public sealed class OddMembers
{
  private readonly string[] _items = ["a"];

  public string PrivateGetter { private get; set; } = "hidden";

  public string Throws => throw new InvalidOperationException("boom");

  public string Visible => "shown";

  public string WriteOnly { set => _ = value; }

  public string this[int index] => _items[index];
}
