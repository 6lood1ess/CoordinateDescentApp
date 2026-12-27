using OpenTK.Mathematics;

namespace CoordinateDescentApp.Charting {
  // 2D-оверлей поверх OpenGL-сцены: оси, подписи осей, "Старт", "Минимум"
  public static class TextOverlay {
    public static void Draw(
      Graphics g,
      int width,
      int height,
      Matrix4 viewProjection,
      Vector3? startPoint,
      Vector3? minPoint,
      Vector3 axisOrigin,
      Vector3 axisXEnd,
      Vector3 axisYEnd,
      Vector3 axisZEnd,
      string xLabel = "X",
      string yLabel = "f(x, y)",
      string zLabel = "Y") {

      if (g == null || width <= 0 || height <= 0) return;

      g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
      g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

      using var font = new Font("Segoe UI", 9f, FontStyle.Bold);
      using var smallFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
      using var axisPen = new Pen(Color.FromArgb(115, 125, 145), 1.8f);
      using var startBrush = new SolidBrush(Color.FromArgb(30, 150, 85));
      using var minBrush = new SolidBrush(Color.FromArgb(210, 55, 55));
      using var markerOutline = new Pen(Color.White, 1.5f);
      using var textBrush = new SolidBrush(Color.FromArgb(40, 44, 55));
      using var axisBrush = new SolidBrush(Color.FromArgb(80, 92, 110));

      // Оси
      DrawLine3D(g, axisPen, viewProjection, width, height, axisOrigin, axisXEnd);
      DrawLine3D(g, axisPen, viewProjection, width, height, axisOrigin, axisYEnd);
      DrawLine3D(g, axisPen, viewProjection, width, height, axisOrigin, axisZEnd);

      DrawText3D(g, axisBrush, smallFont, viewProjection, width, height, axisXEnd, xLabel, 5, -18);
      DrawText3D(g, axisBrush, smallFont, viewProjection, width, height, axisYEnd, yLabel, 5, -18);
      DrawText3D(g, axisBrush, smallFont, viewProjection, width, height, axisZEnd, zLabel, 5, -18);

      // Минимум
      if (minPoint.HasValue) {
        DrawMarker3D(g, viewProjection, width, height, minPoint.Value, 5.5f, minBrush, markerOutline);
        DrawText3D(g, minBrush, font, viewProjection, width, height, minPoint.Value, "Минимум", 9, -20);
      }

      // Старт
      if (startPoint.HasValue) {
        DrawMarker3D(g, viewProjection, width, height, startPoint.Value, 5f, startBrush, markerOutline);
        DrawText3D(g, startBrush, font, viewProjection, width, height, startPoint.Value, "Старт", 9, -20);
      }
    }

    private static bool TryProject(
      Matrix4 vp, Vector3 p, int width, int height, out Vector2 screen) {

      Vector4 clip = new Vector4(p, 1f) * vp;
      if (Math.Abs(clip.W) < 1e-6f) {
        screen = default;
        return false;
      }

      float ndcX = clip.X / clip.W;
      float ndcY = clip.Y / clip.W;
      float ndcZ = clip.Z / clip.W;

      if (clip.W <= 0f || ndcZ < -1f || ndcZ > 1f) {
        screen = default;
        return false;
      }

      screen = new Vector2(
        (ndcX * 0.5f + 0.5f) * width,
        (1f - (ndcY * 0.5f + 0.5f)) * height);
      return true;
    }

    private static void DrawLine3D(
      Graphics g, Pen pen, Matrix4 vp, int w, int h, Vector3 a, Vector3 b) {
      if (!TryProject(vp, a, w, h, out var pa)) return;
      if (!TryProject(vp, b, w, h, out var pb)) return;
      g.DrawLine(pen, pa.X, pa.Y, pb.X, pb.Y);
    }

    private static void DrawMarker3D(
      Graphics g, Matrix4 vp, int w, int h, Vector3 p, float radius,
      Brush brush, Pen outline) {
      if (!TryProject(vp, p, w, h, out var pp)) return;
      g.FillEllipse(brush, pp.X - radius, pp.Y - radius, radius * 2, radius * 2);
      g.DrawEllipse(outline, pp.X - radius, pp.Y - radius, radius * 2, radius * 2);
    }

    private static void DrawText3D(
      Graphics g, Brush brush, Font font, Matrix4 vp, int w, int h,
      Vector3 p, string text, float offsetX, float offsetY) {

      if (!TryProject(vp, p, w, h, out var pp)) return;

      var size = g.MeasureString(text, font);
      float x = pp.X + offsetX;
      float y = pp.Y + offsetY;

      // Не даёт подписям уйти за пределы контрола
      x = Math.Clamp(x, 2f, Math.Max(2f, w - size.Width - 4f));
      y = Math.Clamp(y, 2f, Math.Max(2f, h - size.Height - 4f));

      using var backBrush = new SolidBrush(Color.FromArgb(225, 255, 255, 255));
      using var backPen = new Pen(Color.FromArgb(220, 224, 230), 1f);
      var rect = new RectangleF(x - 2f, y, size.Width + 4f, size.Height);
      g.FillRectangle(backBrush, rect);
      g.DrawRectangle(backPen, rect.X, rect.Y, rect.Width, rect.Height);
      g.DrawString(text, font, brush, x, y);
    }
  }
}
