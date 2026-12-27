using CoordinateDescentApp.Models;

namespace CoordinateDescentApp.Charting {
  public interface IChart3DBuilder {
    void Build(
      string expression,
      IReadOnlyList<CoordinateDescentStep> steps,
      double? minX,
      double? minY,
      bool hasMinimum);
  }
}