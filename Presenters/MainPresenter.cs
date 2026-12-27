using CoordinateDescentApp.Infrastructure;
using CoordinateDescentApp.Models;
using CoordinateDescentApp.Services;
using CoordinateDescentApp.Validators;
using CoordinateDescentApp.Views;

namespace CoordinateDescentApp.Presenters {
  public class MainPresenter {
    private readonly IMainView _view;
    private readonly IInputValidator _validator;
    private readonly ICoordinateDescentSolver _solver;

    private CancellationTokenSource _cts;
    private Task _currentTask;

    public MainPresenter(
      IMainView view,
      IInputValidator validator,
      ICoordinateDescentSolver solver) {

      _view = view ?? throw new ArgumentNullException(nameof(view));
      _validator = validator ?? throw new ArgumentNullException(nameof(validator));
      _solver = solver ?? throw new ArgumentNullException(nameof(solver));

      _view.CalculateRequested += OnCalculateRequested;
      _view.StopRequested += OnStopRequested;
      _view.ClearRequested += OnClearRequested;
      _view.StartAnimationRequested += OnStartAnimationRequested;
      _view.PauseAnimationRequested += OnPauseAnimationRequested;
      _view.ReplayAnimationRequested += OnReplayAnimationRequested;
    }

    private void OnCalculateRequested(object sender, EventArgs e) {
      if (_currentTask != null && !_currentTask.IsCompleted) {
        _view.ShowInfo("Расчёт уже выполняется");
        return;
      }

      var validation = _validator.Validate(
        _view.FunctionExpression,
        _view.X0Text,
        _view.Y0Text,
        _view.StepText,
        _view.EpsilonText);

      if (!validation.IsValid) {
        _view.ShowError(validation.ErrorMessage);
        return;
      }

      NumberParser.TryParse(_view.X0Text, out double x0);
      NumberParser.TryParse(_view.Y0Text, out double y0);
      NumberParser.TryParse(_view.StepText, out double h);
      NumberParser.TryParse(_view.EpsilonText, out double eps);

      string expr = _view.FunctionExpression;

      var parameters = new CoordinateDescentParameters(
        new FunctionDefinition2D(expr), x0, y0, h, eps);

      _cts?.Dispose();
      _cts = new CancellationTokenSource();

      var token = _cts.Token;

      _view.SetCalculatingState(true);
      _view.ClearSteps();
      _view.ClearMinimum();
      _view.ClearCancelledStatus();

      _currentTask = Task.Run(() => {
        try {
          var result = _solver.Solve(parameters, token);

          _view.Invoke(() => {
            if (result.IsCancelled) {
              _view.ShowSteps(result.Steps);
              _view.ShowCancelledStatus(
                "Расчёт намеренно остановлен. Минимум не найден");
              _view.BuildChart3D(expr, result.Steps, null, null, false);
            } else {
              _view.ClearSteps();
              _view.ShowSteps(result.Steps);

              string minimumText =
                $"x* = {result.X:F6}{Environment.NewLine}" +
                $"y* = {result.Y:F6}{Environment.NewLine}" +
                $"f(x*, y*) = {result.FunctionValue:F6}{Environment.NewLine}" +
                $"Точек траектории: {result.Steps.Count}";

              _view.ShowMinimum(minimumText);
              _view.BuildChart3D(
                expr, result.Steps, result.X, result.Y, true);
            }

            _view.SetCalculatingState(false);
          });

        } catch (OperationCanceledException) {
          _view.Invoke(() => {
            _view.ShowCancelledStatus(
              "Расчёт намеренно остановлен. Минимум не найден");
            _view.SetCalculatingState(false);
          });

        } catch (Exception ex) {
          _view.Invoke(() => {
            _view.ShowError(ex.Message);
            _view.SetCalculatingState(false);
          });
        }
      }, token);
    }

    private void OnStopRequested(object sender, EventArgs e) {
      if (_cts != null && !_cts.IsCancellationRequested) {
        _cts.Cancel();
      }
    }

    private void OnClearRequested(object sender, EventArgs e) {
      if (_cts != null && !_cts.IsCancellationRequested) {
        _cts.Cancel();
      }

      _view.ClearSteps();
      _view.ClearMinimum();
      _view.ClearCancelledStatus();
      _view.SetCalculatingState(false);
    }

    private void OnStartAnimationRequested(object sender, EventArgs e) {
    }

    private void OnPauseAnimationRequested(object sender, EventArgs e) {
    }

    private void OnReplayAnimationRequested(object sender, EventArgs e) {
    }
  }
}