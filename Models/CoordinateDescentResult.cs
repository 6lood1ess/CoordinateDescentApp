namespace CoordinateDescentApp.Models {
  public class CoordinateDescentResult {
    public double X { get; set; }
    public double Y { get; set; }
    public double FunctionValue { get; set; }
    public bool IsCancelled { get; set; }
    public List<CoordinateDescentStep> Steps { get; set; } = new List<CoordinateDescentStep>();
  }
}