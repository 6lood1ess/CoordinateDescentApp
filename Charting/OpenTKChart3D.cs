using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using OpenTK.GLControl;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using CoordinateDescentApp.Models;
using CoordinateDescentApp.Services;
using CoordinateDescentApp.Theme;

namespace CoordinateDescentApp.Charting {
  public class OpenTKChart3D : GLControl {
    private readonly IFunction2DEvaluator _evaluator;
    private readonly SurfaceMeshBuilder _meshBuilder;

    private SurfaceData? _surface;
    private int _surfaceVao, _surfaceVbo, _surfaceColorVbo, _surfaceEbo, _surfaceGridEbo;
    private int _surfaceIndexCount;
    private int _surfaceGridIndexCount;

    private int _routeVao, _routeVbo;
    private int _routeVertexCount;
    private IReadOnlyList<CoordinateDescentStep> _steps = Array.Empty<CoordinateDescentStep>();

    private int _shaderProgram;
    private int _lineShaderProgram;
    private int _overlayProgram;
    private int _overlayVao, _overlayVbo, _overlayTexture;
    private bool _overlayDirty = true;

    // Камера орбитальная:
    // углы в радианах, _distance - множитель зума
    private float _yaw = -0.45f;
    private float _pitch = 0.58f;
    private float _distance = 1.0f;

    private const float FovDegrees = 42f;
    private const float SceneRadius = 1.5f;

    // Нормализация сцены:
    // исходные (x, f, y) => ограниченный параллелепипед
    private Matrix4 _model = Matrix4.Identity;
    private Matrix4 _lastMvp = Matrix4.Identity;
    private Matrix4 _lastVp = Matrix4.Identity;
    private bool _hasScene;

    private Vector3? _startPointNorm;
    private Vector3? _minPointNorm;
    private float _routeLift;

    private bool _surfaceDirty;
    private bool _routeDirty;

    private bool _mouseDown;
    private Point _lastMouse;

    private System.Windows.Forms.Timer _animTimer;
    private int _animVisiblePoints;
    private int _animSpeedPointsPerSecond = 20;
    private bool _animPaused;
    private bool _animRunning;
    private double _animAccumulator;
    private double _lastAnimTime;

    private string _expression = "x*x + y*y";

    public OpenTKChart3D() {
      _evaluator = new Function2DEvaluator();
      _meshBuilder = new SurfaceMeshBuilder(_evaluator);

      this.Dock = DockStyle.Fill;
      this.BackColor = AppTheme.Card;

      this.API = ContextAPI.OpenGL;
      this.APIVersion = new Version(3, 3, 0, 0);
      this.Profile = ContextProfile.Core;
      this.IsEventDriven = true;

      this.Load += OnLoad;
      this.Paint += OnPaint;
      this.Resize += OnResize;
      this.MouseDown += OnMouseDown;
      this.MouseUp += OnMouseUp;
      this.MouseMove += OnMouseMove;
      this.MouseWheel += OnMouseWheel;

      _animTimer = new System.Windows.Forms.Timer { Interval = 33 };
      _animTimer.Tick += OnAnimTick;
    }

    public void SetExpression(string expression) {
      _expression = expression;
    }

    public void SetAnimationSpeed(int pointsPerSecond) {
      _animSpeedPointsPerSecond = Math.Max(1, pointsPerSecond);
    }

    public void StartAnimation() {
      if (_steps.Count < 2) return;

      _animVisiblePoints = 0;
      _animPaused = false;
      _animRunning = true;
      _animAccumulator = 0;
      _lastAnimTime = NowSeconds();
      _animTimer.Start();
      this.Invalidate();
    }

    public void PauseAnimation() {
      if (!_animRunning) return;
      _animPaused = !_animPaused;
      _lastAnimTime = NowSeconds();
    }

    public void ReplayAnimation() {
      if (_steps.Count < 2) return;

      _animVisiblePoints = 0;
      _animPaused = false;
      _animRunning = true;
      _animAccumulator = 0;
      _lastAnimTime = NowSeconds();
      _animTimer.Start();
      this.Invalidate();
    }

    public void BuildChart(
      string expression,
      IReadOnlyList<CoordinateDescentStep> steps,
      double? minX,
      double? minY,
      bool hasMinimum) {

      _expression = expression;
      _steps = steps ?? Array.Empty<CoordinateDescentStep>();

      _animTimer.Stop();
      _animRunning = false;
      _animPaused = false;
      _animAccumulator = 0;

      ComputeBounds(hasMinimum, minX, minY,
                    out double xMin, out double xMax,
                    out double yMin, out double yMax);

      _surface = _meshBuilder.Build(
        expression, xMin, xMax, yMin, yMax, 80);

      double xRange = Math.Max(xMax - xMin, 1e-9);
      double zRange = Math.Max(yMax - yMin, 1e-9);
      double fRange = _surface.FMax - _surface.FMin;

      double cx = (xMin + xMax) * 0.5;
      double cz = (yMin + yMax) * 0.5;
      double cy = (_surface.FMin + _surface.FMax) * 0.5;

      float sx = 1.90f / (float)xRange;
      float sz = 1.90f / (float)zRange;
      float sy = fRange > 1e-9 ? 1.10f / (float)fRange : 0f;

      _model = Matrix4.CreateTranslation(
                 (float)(-cx), (float)(-cy), (float)(-cz))
               * Matrix4.CreateScale(sx, sy, sz);

      _routeLift = (float)(Math.Max(fRange, 1.0) * 0.012);

      if (_steps.Count > 0) {
        var s0 = _steps[0];
        var rawStart = new Vector3(
          (float)s0.X, (float)s0.F + _routeLift, (float)s0.Y);
        _startPointNorm = Vector3.TransformPosition(rawStart, _model);
      } else {
        _startPointNorm = null;
      }

      if (hasMinimum && _steps.Count > 0) {
        var last = _steps[_steps.Count - 1];
        var rawMin = new Vector3(
          (float)last.X, (float)last.F + _routeLift, (float)last.Y);
        _minPointNorm = Vector3.TransformPosition(rawMin, _model);
      } else {
        _minPointNorm = null;
      }

      _hasScene = true;
      _surfaceDirty = true;
      _routeDirty = true;
      _overlayDirty = true;

      UploadSurface();
      UploadRoute();

      // После расчёта показывает весь маршрут целиком
      _animVisiblePoints = _steps.Count;
      this.Invalidate();
    }

    private void ComputeBounds(
      bool hasMinimum, double? minX, double? minY,
      out double xMin, out double xMax,
      out double yMin, out double yMax) {

      double xLo = double.PositiveInfinity, xHi = double.NegativeInfinity;
      double yLo = double.PositiveInfinity, yHi = double.NegativeInfinity;

      foreach (var s in _steps) {
        if (s.X < xLo) xLo = s.X;
        if (s.X > xHi) xHi = s.X;
        if (s.Y < yLo) yLo = s.Y;
        if (s.Y > yHi) yHi = s.Y;
      }

      bool hasSteps = !double.IsInfinity(xLo);

      if (hasMinimum && hasSteps) {
        double cx = minX ?? _steps[_steps.Count - 1].X;
        double cy = minY ?? _steps[_steps.Count - 1].Y;

        double maxDist = 0;
        foreach (var s in _steps) {
          double ddx = s.X - cx;
          double ddy = s.Y - cy;
          double dist = Math.Sqrt(ddx * ddx + ddy * ddy);
          if (dist > maxDist) maxDist = dist;
        }

        maxDist = Math.Max(maxDist, 1.0);
        double half = maxDist * 1.15 + 0.35;

        xMin = cx - half;
        xMax = cx + half;
        yMin = cy - half;
        yMax = cy + half;
        return;
      }

      if (!hasSteps) {
        xLo = -5; xHi = 5; yLo = -5; yHi = 5;
      }

      double dx = xHi - xLo;
      double dy = yHi - yLo;

      if (dx < 1e-6) dx = 1.0;
      if (dy < 1e-6) dy = 1.0;

      double padX = Math.Max(dx * 0.3, 0.5);
      double padY = Math.Max(dy * 0.3, 0.5);

      xMin = xLo - padX;
      xMax = xHi + padX;
      yMin = yLo - padY;
      yMax = yHi + padY;
    }

    private void OnLoad(object sender, EventArgs e) {
      MakeCurrent();

      _shaderProgram = CreateShaderProgram(
        vertexSource: @"#version 330 core
          layout(location = 0) in vec3 aPos;
          layout(location = 1) in vec3 aColor;
          uniform mat4 uModelViewProjection;
          uniform mat4 uModelView;
          out vec3 vColor;
          out vec3 vViewPos;
          void main() {
            vColor = aColor;
            vViewPos = (uModelView * vec4(aPos, 1.0)).xyz;
            gl_Position = uModelViewProjection * vec4(aPos, 1.0);
          }",
        fragmentSource: @"#version 330 core
          in vec3 vColor;
          in vec3 vViewPos;
          out vec4 FragColor;
          void main() {
            // Normal in view space from position derivatives
            vec3 n = normalize(cross(dFdx(vViewPos), dFdy(vViewPos)));
            if (!gl_FrontFacing) n = -n;
            vec3 lightDir = normalize(vec3(0.35, 0.65, 0.70));
            float diffuse = max(dot(n, lightDir), 0.0);
            float lighting = 0.62 + 0.38 * diffuse;
            FragColor = vec4(vColor * lighting, 1.0);
          }");

      _lineShaderProgram = CreateShaderProgram(
        vertexSource: @"#version 330 core
          layout(location = 0) in vec3 aPos;
          uniform mat4 uModelViewProjection;
          void main() {
            gl_Position = uModelViewProjection * vec4(aPos, 1.0);
          }",
        fragmentSource: @"#version 330 core
          uniform vec4 uColor;
          out vec4 FragColor;
          void main() {
            FragColor = uColor;
          }");

      _overlayProgram = CreateShaderProgram(
        vertexSource: @"#version 330 core
          layout(location = 0) in vec2 aPos;
          layout(location = 1) in vec2 aUv;
          out vec2 vUv;
          void main() {
            vUv = aUv;
            gl_Position = vec4(aPos, 0.0, 1.0);
          }",
        fragmentSource: @"#version 330 core
          in vec2 vUv;
          uniform sampler2D uTex;
          out vec4 FragColor;
          void main() {
            FragColor = texture(uTex, vUv);
          }");

      float[] quad = {
        -1f, -1f, 0f, 1f,
         1f, -1f, 1f, 1f,
        -1f,  1f, 0f, 0f,
         1f,  1f, 1f, 0f
      };
      _overlayVao = GL.GenVertexArray();
      _overlayVbo = GL.GenBuffer();
      GL.BindVertexArray(_overlayVao);
      GL.BindBuffer(BufferTarget.ArrayBuffer, _overlayVbo);
      GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float),
                    quad, BufferUsageHint.StaticDraw);
      GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
      GL.EnableVertexAttribArray(0);
      GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
      GL.EnableVertexAttribArray(1);
      GL.BindVertexArray(0);

      GL.Enable(EnableCap.DepthTest);
      GL.DepthFunc(DepthFunction.Lequal);
      GL.ClearDepth(1.0);
      GL.Disable(EnableCap.CullFace);

      if (_surfaceDirty) UploadSurface();
      if (_routeDirty) UploadRoute();
    }

    private void OnResize(object sender, EventArgs e) {
      if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
      if (Context == null) return;
      MakeCurrent();
      GL.Viewport(0, 0, Width, Height);
      _overlayDirty = true;
      this.Invalidate();
    }

    private void OnPaint(object sender, PaintEventArgs e) {
      if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
      if (Context == null) return;

      if (!Context.IsCurrent) {
        MakeCurrent();
      }

      GL.Viewport(0, 0, Width, Height);

      GL.ClearColor(
        AppTheme.Card.R / 255f,
        AppTheme.Card.G / 255f,
        AppTheme.Card.B / 255f,
        1f);

      GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

      if (_surface != null && _shaderProgram != 0) {
        if (_surfaceDirty) UploadSurface();
        if (_routeDirty) UploadRoute();

        if (_surfaceVao != 0) {
          float aspect = (float)Width / Height;
          BuildMatrices(aspect, out Matrix4 view, out Matrix4 modelView,
                        out Matrix4 mvp, out Matrix4 vp);

          _lastMvp = mvp;
          _lastVp = vp;

          // Поверхность с лёгким смещением по глубине, чтобы сетка не мерцала
          GL.Enable(EnableCap.DepthTest);
          GL.DepthMask(true);
          GL.Enable(EnableCap.PolygonOffsetFill);
          GL.PolygonOffset(1.0f, 1.0f);

          GL.UseProgram(_shaderProgram);
          int locMvp = GL.GetUniformLocation(_shaderProgram, "uModelViewProjection");
          GL.UniformMatrix4(locMvp, false, ref _lastMvp);
          int locMv = GL.GetUniformLocation(_shaderProgram, "uModelView");
          GL.UniformMatrix4(locMv, false, ref modelView);

          GL.BindVertexArray(_surfaceVao);
          GL.BindBuffer(BufferTarget.ElementArrayBuffer, _surfaceEbo);
          GL.DrawElements(PrimitiveType.Triangles, _surfaceIndexCount,
                          DrawElementsType.UnsignedInt, 0);

          GL.Disable(EnableCap.PolygonOffsetFill);

          // Сетка по поверхности
          if (_surfaceGridIndexCount > 0) {
            GL.UseProgram(_lineShaderProgram);
            int locGridMvp = GL.GetUniformLocation(_lineShaderProgram, "uModelViewProjection");
            GL.UniformMatrix4(locGridMvp, false, ref _lastMvp);
            int locGridColor = GL.GetUniformLocation(_lineShaderProgram, "uColor");
            GL.Uniform4(locGridColor, 0.05f, 0.03f, 0.10f, 0.32f);

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.DepthMask(false);

            GL.BindVertexArray(_surfaceVao);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, _surfaceGridEbo);
            GL.LineWidth(1f);
            GL.DrawElements(PrimitiveType.Lines, _surfaceGridIndexCount,
                            DrawElementsType.UnsignedInt, 0);

            GL.DepthMask(true);
            GL.Disable(EnableCap.Blend);
          }

          // Маршрут спуска всегда поверх поверхности
          if (_routeVertexCount >= 2 && _animVisiblePoints >= 2 && _steps.Count >= 2) {
            int visible = Math.Clamp(_animVisiblePoints, 0, _routeVertexCount);

            GL.Disable(EnableCap.DepthTest);

            GL.UseProgram(_lineShaderProgram);
            int locRouteMvp = GL.GetUniformLocation(_lineShaderProgram, "uModelViewProjection");
            GL.UniformMatrix4(locRouteMvp, false, ref _lastMvp);
            int locRouteColor = GL.GetUniformLocation(_lineShaderProgram, "uColor");
            GL.Uniform4(locRouteColor, 0.0f, 0.85f, 1.0f, 1.0f);

            GL.BindVertexArray(_routeVao);
            GL.LineWidth(3.5f);
            GL.DrawArrays(PrimitiveType.LineStrip, 0, visible);
            GL.LineWidth(1f);

            GL.Enable(EnableCap.DepthTest);
          }

          GL.BindVertexArray(0);
        }
      }

      if (_hasScene && _overlayProgram != 0) {
        if (_overlayDirty) UpdateOverlayTexture();

        if (_overlayTexture != 0) {
          GL.Disable(EnableCap.DepthTest);
          GL.Enable(EnableCap.Blend);
          GL.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

          GL.UseProgram(_overlayProgram);
          int locTex = GL.GetUniformLocation(_overlayProgram, "uTex");
          GL.ActiveTexture(TextureUnit.Texture0);
          GL.BindTexture(TextureTarget.Texture2D, _overlayTexture);
          GL.Uniform1(locTex, 0);

          GL.BindVertexArray(_overlayVao);
          GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
          GL.BindVertexArray(0);

          GL.Disable(EnableCap.Blend);
          GL.Enable(EnableCap.DepthTest);
        }
      }

      this.SwapBuffers();
    }

    private void BuildMatrices(
      float aspect, out Matrix4 view, out Matrix4 modelView,
      out Matrix4 mvp, out Matrix4 vp) {

      var projection = Matrix4.CreatePerspectiveFieldOfView(
        MathHelper.DegreesToRadians(FovDegrees), aspect, 0.1f, 200f);

      // Автоматически подбирает дистанцию, чтобы сцена целиком помещалась
      // при любом соотношении сторон карточки (с запасом по краям)
      float halfFovV = MathHelper.DegreesToRadians(FovDegrees * 0.5f);
      float halfFovH = MathF.Atan(MathF.Tan(halfFovV) * MathF.Max(aspect, 0.1f));
      float minHalfFov = MathF.Min(halfFovV, halfFovH);
      float fitDistance = SceneRadius / MathF.Max(MathF.Sin(minHalfFov), 0.05f);
      float radius = fitDistance * _distance;

      float cp = MathF.Cos(_pitch);
      float sp = MathF.Sin(_pitch);
      var eye = new Vector3(
        radius * cp * MathF.Sin(_yaw),
        radius * sp,
        radius * cp * MathF.Cos(_yaw));

      var target = new Vector3(0f, -0.04f, 0f);
      view = Matrix4.LookAt(eye, target, Vector3.UnitY);
      vp = view * projection;
      modelView = _model * view;
      mvp = modelView * projection;
    }

    private void UpdateOverlayTexture() {
      if (Width <= 0 || Height <= 0) return;
      if (!IsHandleCreated || Context == null) return;
      if (!Context.IsCurrent) MakeCurrent();

      int w = Width;
      int h = Height;

      using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) {
        using (var g = Graphics.FromImage(bmp)) {
          g.Clear(Color.Transparent);

          // Оси в нормализованном пространстве сцены
          const float ax = 0.95f;
          const float az = 0.95f;
          const float yBottom = -0.55f;

          var origin = new Vector3(-ax, yBottom, -az);
          var xEnd = new Vector3(ax + 0.10f, yBottom, -az);
          var yEnd = new Vector3(-ax, 0.82f, -az);
          var zEnd = new Vector3(-ax, yBottom, az + 0.10f);

          TextOverlay.Draw(
            g, w, h,
            _lastVp,
            _startPointNorm,
            _minPointNorm,
            origin, xEnd, yEnd, zEnd,
            "X", "f(x, y)", "Y");
        }

        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try {
          if (_overlayTexture == 0) _overlayTexture = GL.GenTexture();
          GL.BindTexture(TextureTarget.Texture2D, _overlayTexture);
          GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
          GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
          GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
          GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
          GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4);

          if (data.Stride == w * 4) {
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, w, h, 0,
              OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
          } else {
            var bytes = new byte[w * h * 4];
            for (int y = 0; y < h; y++) {
              Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), bytes, y * w * 4, w * 4);
            }
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, w, h, 0,
              OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, bytes);
          }
          GL.BindTexture(TextureTarget.Texture2D, 0);
        } finally {
          bmp.UnlockBits(data);
        }
      }

      _overlayDirty = false;
    }

    private void UploadSurface() {
      if (_surface == null) return;

      if (!IsHandleCreated || Context == null) {
        _surfaceDirty = true;
        return;
      }

      if (!Context.IsCurrent) MakeCurrent();

      if (_surfaceVao == 0) {
        _surfaceVao = GL.GenVertexArray();
        _surfaceVbo = GL.GenBuffer();
        _surfaceColorVbo = GL.GenBuffer();
        _surfaceEbo = GL.GenBuffer();
        _surfaceGridEbo = GL.GenBuffer();
      }

      GL.BindVertexArray(_surfaceVao);

      GL.BindBuffer(BufferTarget.ArrayBuffer, _surfaceVbo);
      GL.BufferData(BufferTarget.ArrayBuffer,
        _surface.Vertices.Length * sizeof(float),
        _surface.Vertices, BufferUsageHint.StaticDraw);
      GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 0, 0);
      GL.EnableVertexAttribArray(0);

      GL.BindBuffer(BufferTarget.ArrayBuffer, _surfaceColorVbo);
      GL.BufferData(BufferTarget.ArrayBuffer,
        _surface.Colors.Length * sizeof(float),
        _surface.Colors, BufferUsageHint.StaticDraw);
      GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 0, 0);
      GL.EnableVertexAttribArray(1);

      GL.BindBuffer(BufferTarget.ElementArrayBuffer, _surfaceEbo);
      GL.BufferData(BufferTarget.ElementArrayBuffer,
        _surface.Indices.Length * sizeof(uint),
        _surface.Indices, BufferUsageHint.StaticDraw);

      GL.BindBuffer(BufferTarget.ElementArrayBuffer, _surfaceGridEbo);
      GL.BufferData(BufferTarget.ElementArrayBuffer,
        _surface.GridIndices.Length * sizeof(uint),
        _surface.GridIndices, BufferUsageHint.StaticDraw);

      _surfaceIndexCount = _surface.Indices.Length;
      _surfaceGridIndexCount = _surface.GridIndices.Length;

      GL.BindVertexArray(0);
      _surfaceDirty = false;
    }

    private void UploadRoute() {
      if (!IsHandleCreated || Context == null) {
        _routeDirty = true;
        return;
      }

      if (!Context.IsCurrent) MakeCurrent();

      if (_routeVao == 0) {
        _routeVao = GL.GenVertexArray();
        _routeVbo = GL.GenBuffer();
      }

      int count = _steps.Count;
      var data = new float[Math.Max(count, 1) * 3];

      for (int i = 0; i < count; ++i) {
        data[i * 3] = (float)_steps[i].X;
        data[i * 3 + 1] = (float)_steps[i].F + _routeLift;
        data[i * 3 + 2] = (float)_steps[i].Y;
      }

      GL.BindVertexArray(_routeVao);
      GL.BindBuffer(BufferTarget.ArrayBuffer, _routeVbo);
      GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float), data, BufferUsageHint.DynamicDraw);
      GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 0, 0);
      GL.EnableVertexAttribArray(0);

      _routeVertexCount = count;
      _routeDirty = false;
    }

    private static double NowSeconds() =>
      Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private void OnAnimTick(object sender, EventArgs e) {
      double now = NowSeconds();

      if (!_animRunning) return;

      if (_animPaused) {
        _lastAnimTime = now;
        return;
      }

      double dt = Math.Clamp(now - _lastAnimTime, 0.0, 0.25);
      _lastAnimTime = now;

      _animAccumulator += dt * _animSpeedPointsPerSecond;
      int add = (int)_animAccumulator;
      if (add > 0) {
        _animAccumulator -= add;
        _animVisiblePoints = Math.Min(_steps.Count, _animVisiblePoints + add);
      }

      if (_animVisiblePoints >= _steps.Count) {
        _animVisiblePoints = _steps.Count;
        _animTimer.Stop();
        _animRunning = false;
      }

      this.Invalidate();
    }

    private void OnMouseDown(object sender, MouseEventArgs e) {
      if (e.Button == MouseButtons.Left) {
        _mouseDown = true;
        _lastMouse = e.Location;
        this.Focus();
      }
    }

    private void OnMouseUp(object sender, MouseEventArgs e) {
      _mouseDown = false;
    }

    private void OnMouseMove(object sender, MouseEventArgs e) {
      if (!_mouseDown) return;

      float dx = e.X - _lastMouse.X;
      float dy = e.Y - _lastMouse.Y;

      _yaw -= dx * 0.008f;
      _pitch = Math.Clamp(_pitch + dy * 0.008f, -1.4f, 1.4f);

      _lastMouse = e.Location;
      _overlayDirty = true;
      this.Invalidate();
    }

    private void OnMouseWheel(object sender, MouseEventArgs e) {
      _distance *= e.Delta > 0 ? 0.9f : 1.1f;
      _distance = Math.Clamp(_distance, 0.35f, 4.0f);
      _overlayDirty = true;
      this.Invalidate();
    }

    private int CreateShaderProgram(string vertexSource, string fragmentSource) {
      int vs = CompileShader(ShaderType.VertexShader, vertexSource);
      int fs = CompileShader(ShaderType.FragmentShader, fragmentSource);

      int program = GL.CreateProgram();
      GL.AttachShader(program, vs);
      GL.AttachShader(program, fs);
      GL.LinkProgram(program);

      GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int status);
      if (status == 0) {
        string log = GL.GetProgramInfoLog(program);
        throw new Exception($"Ошибка линковки шейдера: {log}");
      }

      GL.DeleteShader(vs);
      GL.DeleteShader(fs);
      return program;
    }

    private int CompileShader(ShaderType type, string source) {
      int shader = GL.CreateShader(type);
      GL.ShaderSource(shader, source);
      GL.CompileShader(shader);

      GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
      if (status == 0) {
        string log = GL.GetShaderInfoLog(shader);
        throw new Exception($"Ошибка компиляции шейдера: {log}");
      }

      return shader;
    }

    protected override void Dispose(bool disposing) {
      if (disposing) {
        _animTimer?.Dispose();

        try {
          if (IsHandleCreated && Context != null) {
            if (!Context.IsCurrent) MakeCurrent();

            if (_surfaceVbo != 0) GL.DeleteBuffer(_surfaceVbo);
            if (_surfaceColorVbo != 0) GL.DeleteBuffer(_surfaceColorVbo);
            if (_surfaceEbo != 0) GL.DeleteBuffer(_surfaceEbo);
            if (_surfaceGridEbo != 0) GL.DeleteBuffer(_surfaceGridEbo);
            if (_routeVbo != 0) GL.DeleteBuffer(_routeVbo);
            if (_overlayVbo != 0) GL.DeleteBuffer(_overlayVbo);
            if (_surfaceVao != 0) GL.DeleteVertexArray(_surfaceVao);
            if (_routeVao != 0) GL.DeleteVertexArray(_routeVao);
            if (_overlayVao != 0) GL.DeleteVertexArray(_overlayVao);
            if (_overlayTexture != 0) GL.DeleteTexture(_overlayTexture);
            if (_shaderProgram != 0) GL.DeleteProgram(_shaderProgram);
            if (_lineShaderProgram != 0) GL.DeleteProgram(_lineShaderProgram);
            if (_overlayProgram != 0) GL.DeleteProgram(_overlayProgram);
          }
        } catch {
          // Игнорирование ошибок освобождения GL-ресурсов при закрытии окна
        }
      }

      base.Dispose(disposing);
    }
  }
}
