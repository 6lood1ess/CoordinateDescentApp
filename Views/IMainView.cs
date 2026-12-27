using CoordinateDescentApp.Models;

namespace CoordinateDescentApp.Views {
  public interface IMainView {
    string FunctionExpression { get; }
    string X0Text { get; }
    string Y0Text { get; }
    string StepText { get; }
    string EpsilonText { get; }

    void ShowSteps(IEnumerable<CoordinateDescentStep> steps);
    void ShowMinimum(string minimumText);
    void ShowCancelledStatus(string statusText);
    void Invoke(Action action);
    void ClearSteps();
    void ClearMinimum();
    void ClearCancelledStatus();

    void BuildChart3D(
      string expression,
      IReadOnlyList<CoordinateDescentStep> steps,
      double? minX,
      double? minY,
      bool hasMinimum);

    void SetCalculatingState(bool calculating);

    void ShowError(string message);
    void ShowInfo(string message);

    event EventHandler CalculateRequested;
    event EventHandler StopRequested;
    event EventHandler ClearRequested;
    event EventHandler StartAnimationRequested;
    event EventHandler PauseAnimationRequested;
    event EventHandler ReplayAnimationRequested;
    event EventHandler AnimationSpeedChanged;
  }
}