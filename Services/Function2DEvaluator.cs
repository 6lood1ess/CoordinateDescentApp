using CoordinateDescentApp.Infrastructure;

namespace CoordinateDescentApp.Services {
  public class Function2DEvaluator : IFunction2DEvaluator {
    public double Evaluate(string expression, double x, double y) {
      if (string.IsNullOrWhiteSpace(expression)) {
        throw new ArgumentException("Пустое выражение функции", nameof(expression));
      }

      try {
        var parser = new ExpressionParser(expression);
        double value = parser.Evaluate(x, y);

        if (double.IsNaN(value) || double.IsInfinity(value)) {
          throw new InvalidOperationException(
            $"Функция не определена в точке ({x:F6}; {y:F6})");
        }

        return value;

      } catch (FormatException) {
        throw;
      } catch (DivideByZeroException) {
        throw;
      } catch (InvalidOperationException) {
        throw;
      } catch (Exception ex) {
        throw new FormatException($"Не удалось вычислить '{expression}': {ex.Message}", ex);
      }
    }
  }
}