using CoordinateDescentApp.Infrastructure;
using CoordinateDescentApp.Services;

namespace CoordinateDescentApp.Validators {
  public class InputValidator : IInputValidator {
    private readonly IFunction2DEvaluator _evaluator;

    public InputValidator(IFunction2DEvaluator evaluator) {
      _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    public ValidationResult Validate(
      string functionExpr,
      string x0Text,
      string y0Text,
      string hText,
      string eText) {

      if (string.IsNullOrWhiteSpace(functionExpr)) {
        return ValidationResult.Fail("Введите функцию f(x, y)");
      }

      // Проверка парсинга и вычислимости функции в тестовых точках
      try {
        double test1 = _evaluator.Evaluate(functionExpr, 0.0, 0.0);
        double test2 = _evaluator.Evaluate(functionExpr, 1.0, 1.0);

        if (double.IsNaN(test1) || double.IsInfinity(test1) ||
            double.IsNaN(test2) || double.IsInfinity(test2)) {
          return ValidationResult.Fail("Функция не определена в тестовых точках (0;0) или (1;1)");
        }
      } catch (Exception ex) {
        return ValidationResult.Fail($"Некорректная формула: {ex.Message}");
      }

      if (!NumberParser.TryParse(x0Text, out double x0)) {
        return ValidationResult.Fail("Некорректное значение x0");
      }

      if (!NumberParser.TryParse(y0Text, out double y0)) {
        return ValidationResult.Fail("Некорректное значение y0");
      }

      if (!NumberParser.TryParse(hText, out double h)) {
        return ValidationResult.Fail("Некорректное значение шага h");
      }

      if (!NumberParser.TryParse(eText, out double e)) {
        return ValidationResult.Fail("Некорректное значение точности e");
      }

      if (h <= 0) {
        return ValidationResult.Fail("Шаг h должен быть положительным");
      }

      if (e <= 0) {
        return ValidationResult.Fail("Точность e должна быть положительной");
      }

      if (h <= e) {
        return ValidationResult.Fail("Шаг h должен быть больше точности e");
      }

      // Проверка, что f(x0, y0) вычислима
      try {
        double f0 = _evaluator.Evaluate(functionExpr, x0, y0);

        if (double.IsNaN(f0) || double.IsInfinity(f0)) {
          return ValidationResult.Fail(
            $"Функция не определена в начальной точке ({x0:F6}; {y0:F6})");
        }
      } catch (Exception ex) {
        return ValidationResult.Fail(
          $"Ошибка вычисления f(x0, y0): {ex.Message}");
      }

      return ValidationResult.Ok();
    }
  }
}