using CoordinateDescentApp.Services;

namespace CoordinateDescentApp.Charting {
  public class SurfaceMeshBuilder {
    private readonly IFunction2DEvaluator _evaluator;

    public SurfaceMeshBuilder(IFunction2DEvaluator evaluator) {
      _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
    }

    public SurfaceData Build(
      string expression,
      double xMin, double xMax,
      double yMin, double yMax,
      int resolution = 80) {

      int n = Math.Max(2, resolution);
      var vertices = new float[(n + 1) * (n + 1) * 3];
      var colors = new float[(n + 1) * (n + 1) * 3];

      double fMin = double.PositiveInfinity;
      double fMax = double.NegativeInfinity;

      // Сначала идёт вычисление всех значений, чтобы найти min/max для раскраски
      var values = new double[(n + 1) * (n + 1)];

      for (int i = 0; i <= n; ++i) {
        double x = xMin + (xMax - xMin) * i / n;

        for (int j = 0; j <= n; ++j) {
          double y = yMin + (yMax - yMin) * j / n;
          double f;

          try {
            f = _evaluator.Evaluate(expression, x, y);
            if (double.IsNaN(f) || double.IsInfinity(f)) f = double.NaN;
          } catch {
            f = double.NaN;
          }

          values[i * (n + 1) + j] = f;

          if (!double.IsNaN(f)) {
            if (f < fMin) fMin = f;
            if (f > fMax) fMax = f;
          }
        }
      }

      if (double.IsInfinity(fMin) || double.IsInfinity(fMax)) {
        fMin = 0;
        fMax = 1;
      }

      double span = fMax - fMin;
      if (span < 1e-12) span = 1.0;

      for (int i = 0; i <= n; ++i) {
        double x = xMin + (xMax - xMin) * i / n;

        for (int j = 0; j <= n; ++j) {
          double y = yMin + (yMax - yMin) * j / n;
          double f = values[i * (n + 1) + j];

          if (double.IsNaN(f)) f = fMin;

          int idx = (i * (n + 1) + j) * 3;
          vertices[idx] = (float)x;
          vertices[idx + 1] = (float)f;
          vertices[idx + 2] = (float)y;

          double t = (f - fMin) / span;
          var (r, g, b) = InfernoPalette(t);

          colors[idx] = r;
          colors[idx + 1] = g;
          colors[idx + 2] = b;
        }
      }

      var indices = new List<uint>();
      for (int i = 0; i < n; ++i) {
        for (int j = 0; j < n; ++j) {
          uint a = (uint)(i * (n + 1) + j);
          uint b = (uint)((i + 1) * (n + 1) + j);
          uint c = (uint)(i * (n + 1) + (j + 1));
          uint d = (uint)((i + 1) * (n + 1) + (j + 1));

          indices.Add(a); indices.Add(c); indices.Add(b);
          indices.Add(c); indices.Add(d); indices.Add(b);
        }
      }

      // Сетка из линий по поверхности, чтобы читалась форма чаши/седла
      int gridStep = Math.Max(1, n / 16);
      var gridIndices = new List<uint>();

      for (int i = 0; i <= n; i += gridStep) {
        for (int j = 0; j < n; ++j) {
          gridIndices.Add((uint)(i * (n + 1) + j));
          gridIndices.Add((uint)(i * (n + 1) + j + 1));
        }
      }
      if (n % gridStep != 0) {
        for (int j = 0; j < n; ++j) {
          gridIndices.Add((uint)(n * (n + 1) + j));
          gridIndices.Add((uint)(n * (n + 1) + j + 1));
        }
      }
      for (int j = 0; j <= n; j += gridStep) {
        for (int i = 0; i < n; ++i) {
          gridIndices.Add((uint)(i * (n + 1) + j));
          gridIndices.Add((uint)((i + 1) * (n + 1) + j));
        }
      }
      if (n % gridStep != 0) {
        for (int i = 0; i < n; ++i) {
          gridIndices.Add((uint)(i * (n + 1) + n));
          gridIndices.Add((uint)((i + 1) * (n + 1) + n));
        }
      }

      return new SurfaceData {
        Vertices = vertices,
        Colors = colors,
        Indices = indices.ToArray(),
        GridIndices = gridIndices.ToArray(),
        Resolution = n,
        FMin = fMin,
        FMax = fMax
      };
    }

    private static (float r, float g, float b) InfernoPalette(double t) {
      t = Math.Clamp(t, 0.0, 1.0);

      // Палитра inferno (чёрный => фиолетовый => пурпурный => оранжевый => жёлтый)
      float[][] stops = new float[][] {
        new float[] { 0.001f, 0.000f, 0.014f },
        new float[] { 0.122f, 0.047f, 0.282f },
        new float[] { 0.333f, 0.059f, 0.427f },
        new float[] { 0.533f, 0.133f, 0.416f },
        new float[] { 0.729f, 0.212f, 0.333f },
        new float[] { 0.890f, 0.349f, 0.200f },
        new float[] { 0.976f, 0.549f, 0.039f },
        new float[] { 0.976f, 0.788f, 0.196f },
        new float[] { 0.988f, 1.000f, 0.643f }
      };

      double scaled = t * (stops.Length - 1);
      int i0 = (int)Math.Floor(scaled);
      int i1 = Math.Min(i0 + 1, stops.Length - 1);
      double frac = scaled - i0;

      float r = (float)(stops[i0][0] + (stops[i1][0] - stops[i0][0]) * frac);
      float g = (float)(stops[i0][1] + (stops[i1][1] - stops[i0][1]) * frac);
      float b = (float)(stops[i0][2] + (stops[i1][2] - stops[i0][2]) * frac);

      return (r, g, b);
    }
  }

  public class SurfaceData {
    public float[] Vertices = Array.Empty<float>();
    public float[] Colors = Array.Empty<float>();
    public uint[] Indices = Array.Empty<uint>();
    public uint[] GridIndices = Array.Empty<uint>();
    public int Resolution;
    public double FMin;
    public double FMax;
  }
}
