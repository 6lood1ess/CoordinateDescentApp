namespace CoordinateDescentApp.Models {
  public class FunctionDefinition2D {
    public string Expression { get; }

    public FunctionDefinition2D(string expression) {
      Expression = expression ?? string.Empty;
    }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Expression);
  }
}