using CoordinateDescentApp.Models;

namespace CoordinateDescentApp.Services {
  public interface ICoordinateDescentSolver {
    CoordinateDescentResult Solve(
      CoordinateDescentParameters parameters,
      CancellationToken cancellationToken);
  }
}