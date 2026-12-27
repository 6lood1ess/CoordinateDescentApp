namespace CoordinateDescentApp.Validators {
  public interface IInputValidator {
    ValidationResult Validate(
      string functionExpr,
      string x0Text,
      string y0Text,
      string hText,
      string eText);
  }
}