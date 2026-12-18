namespace Strata.Logging.Tests.Models;

public sealed class Node
{
  public string Name { get; set; } = string.Empty;

  public Node? Next { get; set; }
}
