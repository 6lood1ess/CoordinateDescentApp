using CoordinateDescentApp.Models;

namespace CoordinateDescentApp.Services {
  public class CoordinateDescentSolver : ICoordinateDescentSolver {
    private readonly IFunction2DEvaluator _evaluator;

    public CoordinateDescentSolver(IFunction2DEvaluator evaluator) {
      _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    public CoordinateDescentResult Solve(
      CoordinateDescentParameters parameters,
      CancellationToken cancellationToken) {

      if (parameters == null) {
        throw new ArgumentNullException(nameof(parameters));
      }

      if (parameters.Step <= 0) {
        throw new ArgumentException("Шаг h должен быть положительным");
      }

      if (parameters.Epsilon <= 0) {
        throw new ArgumentException("Точность e должна быть положительной");
      }

      string expr = parameters.Function.Expression;

      if (string.IsNullOrWhiteSpace(expr)) {
        throw new ArgumentException("Пустое выражение функции");
      }

      var result = new CoordinateDescentResult();

      double x = parameters.X0;
      double y = parameters.Y0;
      double h = parameters.Step;

      double currentF = EvaluateSafe(expr, x, y);

      result.Steps.Add(new CoordinateDescentStep {
        Number = 0,
        X = x,
        Y = y,
        F = currentF
      });

      int iteration = 0;

      while (true) {
        if (cancellationToken.IsCancellationRequested) {
          result.IsCancelled = true;
          result.X = x;
          result.Y = y;
          result.FunctionValue = currentF;
          return result;
        }

        // Фиксация состояния на начало внешнего цикла
        double previousF = currentF;
        double prevX = x;
        double prevY = y;

        // Спуск по координате x при фиксированном y
        bool moved = true;

        while (moved) {
          if (cancellationToken.IsCancellationRequested) {
            result.IsCancelled = true;
            result.X = x;
            result.Y = y;
            result.FunctionValue = currentF;
            return result;
          }

          moved = false;

          double fPlus = EvaluateSafe(expr, x + h, y);
          double fMinus = EvaluateSafe(expr, x - h, y);

          if (fPlus < currentF && fPlus <= fMinus) {
            x += h;
            currentF = fPlus;
            moved = true;
          } else if (fMinus < currentF) {
            x -= h;
            currentF = fMinus;
            moved = true;
          }

          if (moved) {
            iteration++;
            result.Steps.Add(new CoordinateDescentStep {
              Number = iteration,
              X = x,
              Y = y,
              F = currentF
            });
          }
        }

        // Спуск по координате y при фиксированном x
        moved = true;

        while (moved) {
          if (cancellationToken.IsCancellationRequested) {
            result.IsCancelled = true;
            result.X = x;
            result.Y = y;
            result.FunctionValue = currentF;
            return result;
          }

          moved = false;

          double fPlus = EvaluateSafe(expr, x, y + h);
          double fMinus = EvaluateSafe(expr, x, y - h);

          if (fPlus < currentF && fPlus <= fMinus) {
            y += h;
            currentF = fPlus;
            moved = true;
          } else if (fMinus < currentF) {
            y -= h;
            currentF = fMinus;
            moved = true;
          }

          if (moved) {
            iteration++;
            result.Steps.Add(new CoordinateDescentStep {
              Number = iteration,
              X = x,
              Y = y,
              F = currentF
            });
          }
        }

        // Двойной критерий остановки:
        // 1) функция стабилизировалась: |f_new - f_old| < e
        // 2) точка стабилизировалась: |x_new - x_old| < e и |y_new - y_old| < e
        bool functionStable = Math.Abs(currentF - previousF) < parameters.Epsilon;
        bool pointStable =
          Math.Abs(x - prevX) < parameters.Epsilon &&
          Math.Abs(y - prevY) < parameters.Epsilon;

        if (functionStable && pointStable) {
          break;
        }

        // Защита от зацикливания: если за полный цикл ни одна координата
        // не сдвинулась и функция не изменилась, то шаг слишком велик для текущего масштаба
        // Шаг уменьшается вдвое
        if (Math.Abs(currentF - previousF) < double.Epsilon &&
            Math.Abs(x - prevX) < double.Epsilon &&
            Math.Abs(y - prevY) < double.Epsilon) {
          h /= 2.0;

          if (h < parameters.Epsilon) {
            break;
          }
        }
      }

      result.X = x;
      result.Y = y;
      result.FunctionValue = currentF;
      result.IsCancelled = false;
      return result;
    }

    private double EvaluateSafe(string expr, double x, double y) {
      double value = _evaluator.Evaluate(expr, x, y);

      if (double.IsNaN(value) || double.IsInfinity(value)) {
        throw new InvalidOperationException(
          $"Функция не определена в точке ({x:F6}; {y:F6})");
      }

      return value;
    }
  }
}