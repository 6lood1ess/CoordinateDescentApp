namespace CoordinateDescentApp.Models {
  public class CoordinateDescentParameters {
    public FunctionDefinition2D Function { get; }
    public double X0 { get; }
    public double Y0 { get; }
    public double Step { get; }
    public double Epsilon { get; }

    public CoordinateDescentParameters(
      FunctionDefinition2D function, double x0, double y0, double step, double epsilon) {
      Function = function;
      X0 = x0;
      Y0 = y0;
      Step = step;
      Epsilon = epsilon;
    }
  }
}