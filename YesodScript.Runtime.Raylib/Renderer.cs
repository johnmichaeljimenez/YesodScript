using System.Numerics;
using Raylib_cs;
using TweenLib;
using YesodScript.Engine.Core;
using YesodScript.Engine.Tools;

namespace YesodScript.Runtime;

public class Camera
{
	public float X;
	public float Y;
	public float Zoom = 1f;

	public Camera() { }

	public Camera(float x, float y, float zoom = 1f)
	{
		X = x;
		Y = y;
		Zoom = zoom;
	}

	public Camera2D ToCamera2D(float offsetX, float offsetY) => new()
	{
		Offset = new Vector2(offsetX, offsetY),
		Target = new Vector2(X, Y),
		Zoom = Zoom,
		Rotation = 0f
	};
}


public class Camera3D
{
	public float FromX;
	public float FromY;
	public float FromZ = 10f;
	public float ToX;
	public float ToY;
	public float ToZ;
	public float Fovy = 45f;
	public bool ShowGrid = false;

	public Camera3D() { }

	public Camera3D(
		float fromX, float fromY, float fromZ = 10f,
		float toX = 0f, float toY = 0f, float toZ = 0f,
		float fovy = 45f)
	{
		FromX = fromX;
		FromY = fromY;
		FromZ = fromZ;
		ToX = toX;
		ToY = toY;
		ToZ = toZ;
		Fovy = fovy;
	}

	public Raylib_cs.Camera3D ToCamera3D() => new()
	{
		Position = new Vector3(FromX, FromZ, FromY),
		Target = new Vector3(ToX, ToZ, ToY),
		Up = new Vector3(0f, 1f, 0f),
		FovY = Fovy,
		Projection = CameraProjection.Perspective
	};
}

public class Renderer : IDisposable
{
	public static readonly IReadOnlyDictionary<string, PathMember> RenderDataMembers = PathMemberCache.Build<RenderData>();
	public static readonly IReadOnlyDictionary<string, PathMember> CameraMembers = PathMemberCache.Build<Camera>();
	public static readonly IReadOnlyDictionary<string, PathMember> RenderData3DMembers = PathMemberCache.Build<RenderData3D>();
	public static readonly IReadOnlyDictionary<string, PathMember> Camera3DMembers = PathMemberCache.Build<Camera3D>();
	public static Renderer Instance { get; private set; }

	private int renderID = 1;   //0 means stale default data
	private readonly Dictionary<int, RenderData> renderList = new();
	private readonly List<RenderData> sortedRenderList = new();
	private bool sortDirty;

	private readonly Dictionary<int, RenderData3D> renderList3D = new();

	private int VirtualWidth;
	private int VirtualHeight;

	private RenderTexture2D rt;

	public Camera Camera = new();
	public Camera3D Camera3D = new();
	public Color BackgroundColor { get; set; } = Color.Black;
	private Camera previousCamera = new();
	private Camera3D previousCamera3D = new();

	public Renderer()
	{
		Instance = this;
		VirtualWidth = (int)GameContent.VirtualResolution.X;
		VirtualHeight = (int)GameContent.VirtualResolution.Y;
		rt = Raylib.LoadRenderTexture(VirtualWidth, VirtualHeight);

		var filter = GameContent.PixelArt ? TextureFilter.Point : TextureFilter.Bilinear;
		Raylib.SetTextureFilter(rt.Texture, filter);

		//0 = no render
		renderID = 1;
	}

	public void Dispose()
	{
		Raylib.UnloadRenderTexture(rt);
	}

	public void ClearRenderData(string filter = "*")
	{
		if (filter.Equals("*"))
		{
			renderList.Clear();
			sortedRenderList.Clear();
			sortDirty = false;

			renderList3D.Clear();
			return;
		}

		foreach (var i in renderList.Values.ToArray())
		{
			if (Utils.IsMatchWildcard(i.Group, filter))
			{
				renderList.Remove(i.ID);
				sortedRenderList.Remove(i);
			}
		}

		foreach (var i in renderList3D.Values.ToArray())
		{
			if (Utils.IsMatchWildcard(i.Group, filter))
			{
				renderList3D.Remove(i.ID);
			}
		}
	}

	public void SetRenderDataState(bool state, string filter = "*")
	{
		foreach (var i in renderList)
		{
			if (Utils.IsMatchWildcard(i.Value.Group, filter))
				i.Value.Disabled = !state;
		}

		foreach (var i in renderList3D)
		{
			if (Utils.IsMatchWildcard(i.Value.Group, filter))
				i.Value.Disabled = !state;
		}
	}

	public void RemoveRenderData(int id)
	{
		if (!renderList.Remove(id, out var data))
			return;

		sortedRenderList.Remove(data);
	}

	public void SortRenderers()
	{
		sortDirty = true;
	}

	private void EnsureSorted()
	{
		if (!sortDirty)
			return;

		sortedRenderList.Sort((a, b) => a.Depth.CompareTo(b.Depth));
		sortDirty = false;
	}

	public RenderData CreateRenderData(float x, float y)
	{
		var newID = renderID++;

		if (renderList.ContainsKey(newID))
			throw new InvalidOperationException($"RenderData with ID '{newID}' already exists.");

		var r = new RenderData();
		r.ID = newID;
		r.X = x;
		r.Y = y;
		r.prevX = x;
		r.prevY = y;

		renderList[r.ID] = r;
		sortedRenderList.Add(r);
		SortRenderers();
		return r;
	}

	public void SnapshotPosition()
	{
		previousCamera = new Camera(Camera.X, Camera.Y, Camera.Zoom);
		previousCamera3D = new Camera3D(
			Camera3D.FromX, Camera3D.FromY, Camera3D.FromZ,
			Camera3D.ToX, Camera3D.ToY, Camera3D.ToZ, Camera3D.Fovy)
		{
			ShowGrid = Camera3D.ShowGrid
		};

		foreach (var i in sortedRenderList)
		{
			i.prevX = i.X;
			i.prevY = i.Y;
		}

		foreach (var i in renderList3D)
		{
			i.Value.prevX = i.Value.X;
			i.Value.prevY = i.Value.Y;
			i.Value.prevZ = i.Value.Z;
		}
	}

	private Camera GetInterpolatedCamera(float alpha) => new(
		InterpolatePosition(previousCamera.X, Camera.X, alpha),
		InterpolatePosition(previousCamera.Y, Camera.Y, alpha),
		previousCamera.Zoom + (Camera.Zoom - previousCamera.Zoom) * alpha);

	private Camera3D GetInterpolatedCamera3D(float alpha) => new(
		InterpolatePosition(previousCamera3D.FromX, Camera3D.FromX, alpha),
		InterpolatePosition(previousCamera3D.FromY, Camera3D.FromY, alpha),
		InterpolatePosition(previousCamera3D.FromZ, Camera3D.FromZ, alpha),
		InterpolatePosition(previousCamera3D.ToX, Camera3D.ToX, alpha),
		InterpolatePosition(previousCamera3D.ToY, Camera3D.ToY, alpha),
		InterpolatePosition(previousCamera3D.ToZ, Camera3D.ToZ, alpha),
		previousCamera3D.Fovy + (Camera3D.Fovy - previousCamera3D.Fovy) * alpha);

	private static float InterpolatePosition(float previous, float current, float alpha) =>
		MathF.Abs(current - previous) > 100f ? current : previous + (current - previous) * alpha;

	public RenderData3D CreateRenderData3D(float x, float y, float z = 0f)
	{
		var newID = renderID++;

		if (renderList3D.ContainsKey(newID))
			throw new InvalidOperationException($"RenderData3D with ID '{newID}' already exists.");

		var r = new RenderData3D();
		r.ID = newID;
		r.X = x;
		r.Y = y;
		r.Z = z;
		r.prevX = x;
		r.prevY = y;
		r.prevZ = z;

		renderList3D[r.ID] = r;
		return r;
	}

	public void RemoveRenderData3D(int id)
	{
		renderList3D.Remove(id);
	}

	public RenderData3D GetRenderData3D(int id)
	{
		if (!renderList3D.TryGetValue(id, out var data))
			throw new InvalidOperationException($"RenderData3D id '{id}' not found.");

		return data;
	}

	public RenderData GetRenderData(int id)
	{
		if (!renderList.TryGetValue(id, out var data))
			throw new InvalidOperationException($"RenderData id '{id}' not found.");

		return data;
	}

	public Vector2 GetVirtualMousePosition()
	{
		return ScreenToVirtual(Raylib.GetMousePosition());
	}

	public Vector2 GetVirtualTouchPosition(int index) =>
		ScreenToVirtual(Raylib.GetTouchPosition(index));

	public Vector2 GetVirtualPointerPosition() =>
		Raylib.GetTouchPointCount() > 0
			? GetVirtualTouchPosition(0)
			: GetVirtualMousePosition();

	public bool IsInsideVirtualScreen(Vector2 virtualPosition) =>
		virtualPosition.X >= 0 &&
		virtualPosition.Y >= 0 &&
		virtualPosition.X < VirtualWidth &&
		virtualPosition.Y < VirtualHeight;

	private Vector2 ScreenToVirtual(Vector2 screenPosition)
	{
		GetRenderScaleAndOffset(out var offsetX, out var offsetY, out var scale);
		if (screenPosition.X < 0 || screenPosition.Y < 0 || scale <= 0)
			return screenPosition;

		return new Vector2(
			(screenPosition.X - offsetX) / scale,
			(screenPosition.Y - offsetY) / scale);
	}

	private void GetRenderScaleAndOffset(out float offsetX, out float offsetY, out float scale)
	{
		var windowWidth = Raylib.GetScreenWidth();
		var windowHeight = Raylib.GetScreenHeight();

		scale = MathF.Min((float)windowWidth / VirtualWidth, (float)windowHeight / VirtualHeight);
		offsetX = (windowWidth - (VirtualWidth * scale)) * 0.5f;
		offsetY = (windowHeight - (VirtualHeight * scale)) * 0.5f;
	}

	public int GetHoveredRenderId(Vector2 virtualMouse)
	{
		EnsureSorted();

		// Pointer positions in the letterbox bars are outside the virtual screen.
		if (!IsInsideVirtualScreen(virtualMouse))
			return -1;

		var worldMouse = ScreenToWorld(virtualMouse);

		for (int i = sortedRenderList.Count - 1; i >= 0; i--)
		{
			var item = sortedRenderList[i];
			if (item.Disabled || !item.IsClickable)
				continue;

			var testPos = item.World ? worldMouse : virtualMouse;
			if (HitTest(item, testPos))
				return item.ID;
		}

		return -1;
	}

	public Vector2 ScreenToWorld(Vector2 screen)
	{
		var cam2d = Camera.ToCamera2D(VirtualWidth * 0.5f, VirtualHeight * 0.5f);
		return Raylib.GetScreenToWorld2D(screen, cam2d);
	}

	public Vector2 WorldToScreen(Vector2 world)
	{
		var cam2d = Camera.ToCamera2D(VirtualWidth * 0.5f, VirtualHeight * 0.5f);
		return Raylib.GetWorldToScreen2D(world, cam2d);
	}

	public Vector3 ScreenToWorld3D(Vector2 screen, float planeZ = 0f)
	{
		var cam3d = Camera3D.ToCamera3D();
		var ray = Raylib.GetScreenToWorldRayEx(screen, cam3d, VirtualWidth, VirtualHeight);

		const float epsilon = 1e-6f;
		if (MathF.Abs(ray.Direction.Y) < epsilon)
			return new Vector3(ray.Position.X, ray.Position.Z, planeZ);

		var t = (planeZ - ray.Position.Y) / ray.Direction.Y;
		var hit = ray.Position + ray.Direction * t;
		return new Vector3(hit.X, hit.Z, planeZ);
	}

	public Vector2 WorldToScreen3D(Vector3 world)
	{
		var cam3d = Camera3D.ToCamera3D();
		var rlPos = new Vector3(world.X, world.Z, world.Y);
		return Raylib.GetWorldToScreenEx(rlPos, cam3d, VirtualWidth, VirtualHeight);
	}

	private static bool HitTest(RenderData item, Vector2 point)
	{
		var bounds = GetBounds(item);
		if (bounds.Width <= 0f || bounds.Height <= 0f)
			return false;

		return Raylib.CheckCollisionPointRec(point, bounds);
	}

	private static Rectangle GetBounds(RenderData item)
	{
		var w = 0f;
		var h = 0f;
		var originX = 0f;
		var originY = 0f;

		if (item.Sprite.Id != 0)
		{
			float baseW, baseH;
			if (item.TileIndex >= 0)
			{
				baseW = RenderData.DefaultTileSize;
				baseH = RenderData.DefaultTileSize;
			}
			else
			{
				var size = item.Sprite.Dimensions;
				baseW = size.X;
				baseH = size.Y;
			}

			w = baseW * MathF.Abs(item.ScaleX);
			h = baseH * MathF.Abs(item.ScaleY);
			originX = w * 0.5f;
			originY = h * 0.5f;
		}
		else if (!string.IsNullOrWhiteSpace(item.Text))
		{
			var font = Assets.Instance.GetFont(item.FontName);
			var textSize = MeasureMultilineText(font, item.Text, item.FontSize, 1f);
			w = textSize.X;
			h = textSize.Y;
			originX = item.TextHAlign switch
			{
				TextHAlign.Left => 0f,
				TextHAlign.Right => w,
				_ => w * 0.5f,
			};
			originY = item.TextVAlign switch
			{
				TextVAlign.Top => 0f,
				TextVAlign.Bottom => h,
				_ => h * 0.5f,
			};
		}
		else
		{
			originX = w * 0.5f;
			originY = h * 0.5f;
		}

		return new Rectangle(item.X - originX, item.Y - originY, w, h);
	}

	private static string[] SplitLines(string text)
	{
		return text.Replace("\\n", "\n").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
	}

	private static Vector2 MeasureMultilineText(Font font, string text, float fontSize, float spacing)
	{
		var lines = SplitLines(text);
		float width = 0f;
		float lineHeight = fontSize;
		float totalHeight = 0f;

		for (var i = 0; i < lines.Length; i++)
		{
			var line = lines[i];
			var size = string.IsNullOrEmpty(line)
				? new Vector2(0f, fontSize)
				: Raylib.MeasureTextEx(font, line, fontSize, spacing);

			if (size.X > width)
				width = size.X;
			if (size.Y > lineHeight)
				lineHeight = size.Y;
		}

		totalHeight = lines.Length == 0 ? fontSize : lineHeight * lines.Length;
		return new Vector2(width, totalHeight);
	}

	private static void DrawMultilineText(
		Font font,
		string text,
		Vector2 origin,
		float fontSize,
		float spacing,
		Color color,
		TextHAlign hAlign,
		TextVAlign vAlign)
	{
		var lines = SplitLines(text);
		if (lines.Length == 0)
			return;

		var blockSize = MeasureMultilineText(font, text, fontSize, spacing);
		var lineHeight = lines.Length > 0 ? blockSize.Y / lines.Length : fontSize;

		var startY = vAlign switch
		{
			TextVAlign.Top => origin.Y,
			TextVAlign.Bottom => origin.Y - blockSize.Y,
			_ => origin.Y - blockSize.Y * 0.5f,
		};

		for (var i = 0; i < lines.Length; i++)
		{
			var line = lines[i];
			var lineWidth = string.IsNullOrEmpty(line)
				? 0f
				: Raylib.MeasureTextEx(font, line, fontSize, spacing).X;

			var lineX = hAlign switch
			{
				TextHAlign.Left => origin.X,
				TextHAlign.Right => origin.X - lineWidth,
				_ => origin.X - lineWidth * 0.5f,
			};
			var lineY = startY + i * lineHeight;

			if (!string.IsNullOrEmpty(line))
				Raylib.DrawTextEx(font, line, new Vector2(lineX, lineY), fontSize, spacing, color);
		}
	}

	public void Draw()
	{
		GetRenderScaleAndOffset(out var offsetX, out var offsetY, out var scale);

		var destRect = new Rectangle(
			offsetX,
			offsetY,
			VirtualWidth * scale,
			VirtualHeight * scale
		);

		var sourceRect = new Rectangle(0, 0, VirtualWidth, -VirtualHeight);
		Raylib.BeginTextureMode(rt);
		{
			// Standard alpha blending also writes srcAlpha into the destination alpha
			// channel, so semi-transparent sprite edges reduce the render texture's
			// alpha below 1. When that texture is blitted to the screen, those edge
			// pixels are blended a second time and show dark/gray outlines. Blend RGB
			// with SRC_ALPHA/ONE_MINUS_SRC_ALPHA, but alpha with ONE/ONE_MINUS_SRC_ALPHA.
			const int glSrcAlpha = 0x0302;
			const int glOneMinusSrcAlpha = 0x0303;
			const int glOne = 1;
			const int glFuncAdd = 0x8006;
			Rlgl.SetBlendFactorsSeparate(
				glSrcAlpha,
				glOneMinusSrcAlpha,
				glOne,
				glOneMinusSrcAlpha,
				glFuncAdd,
				glFuncAdd
			);
			Raylib.BeginBlendMode(BlendMode.CustomSeparate);

			Raylib.ClearBackground(GameContent.Transparent ? Color.Blank : BackgroundColor);

			var alpha = Math.Clamp(RaylibHost.Instance.HzAlpha, 0f, 1f);
			EnsureSorted();

			var cam2d = GetInterpolatedCamera(alpha).ToCamera2D(VirtualWidth * 0.5f, VirtualHeight * 0.5f);
			Raylib.BeginMode2D(cam2d);
			foreach (var item in sortedRenderList)
			{
				if (item.Disabled || !item.World)
					continue;

				DrawItem(item, alpha);
			}
			GameVM.Instance?.OnDebugDraw2DCamera?.Invoke();
			Raylib.EndMode2D();

			var cam3d = GetInterpolatedCamera3D(alpha).ToCamera3D();
			Raylib.BeginMode3D(cam3d);
			if (Camera3D.ShowGrid)
				Raylib.DrawGrid(10, 1f);
			foreach (var item in renderList3D)
			{
				if (item.Value.Disabled)
					continue;

				DrawItem3D(item.Value, alpha);
			}
			Raylib.EndMode3D();

			foreach (var item in sortedRenderList)
			{
				if (item.Disabled || item.World)
					continue;

				DrawItem(item, alpha);
			}
			GameVM.Instance?.OnDebugDrawDefault?.Invoke();
			Raylib.EndBlendMode();
		}
		Raylib.EndTextureMode();

		Raylib.BeginDrawing();
		{
			// the render texture color is already composited/premultiplied with its coverage alpha
			// draw it with premultiplied blending to avoid darkening
			Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
			Raylib.ClearBackground(GameContent.Transparent ? Color.Blank : Color.Black);
			Raylib.DrawTexturePro(rt.Texture, sourceRect, destRect, Vector2.Zero, 0.0f, Color.White);
			Raylib.EndBlendMode();
		}
		Raylib.EndDrawing();
	}

	private void DrawItem(RenderData i, float alpha)
	{
		var maxDist = 100f;
		var drawX = Math.Abs(i.X - i.prevX) > maxDist ? i.X : i.prevX + (i.X - i.prevX) * alpha;
		var drawY = Math.Abs(i.Y - i.prevY) > maxDist ? i.Y : i.prevY + (i.Y - i.prevY) * alpha;

		if (i.Sprite.Id != 0)
		{
			var scaleX = i.ScaleX;
			var scaleY = i.ScaleY;
			float srcX, srcY, srcW, srcH;
			float baseW, baseH;

			if (i.TileIndex >= 0)
			{
				const int tileSize = RenderData.DefaultTileSize;
				var texSize = i.Sprite.Dimensions;
				int columns = Math.Max(1, (int)texSize.X / tileSize);

				int col = i.TileIndex % columns;
				int row = i.TileIndex / columns;

				srcX = col * tileSize;
				srcY = row * tileSize;
				srcW = tileSize;
				srcH = tileSize;

				baseW = tileSize;
				baseH = tileSize;
			}
			else
			{
				var size = i.Sprite.Dimensions;
				srcX = 0;
				srcY = 0;
				srcW = size.X;
				srcH = size.Y;
				baseW = size.X;
				baseH = size.Y;
			}

			var source = new Rectangle(
				srcX,
				srcY,
				scaleX < 0 ? -srcW : srcW,
				scaleY < 0 ? -srcH : srcH
			);

			var destW = baseW * MathF.Abs(scaleX);
			var destH = baseH * MathF.Abs(scaleY);
			var dest = new Rectangle(drawX, drawY, destW, destH);
			var origin = new Vector2(destW * i.OriginX, destH * i.OriginY);

			var c1 = new Color(i.Tint.R, i.Tint.G, i.Tint.B, (byte)Math.Clamp(i.Tint.A * i.Opacity, 0f, 255f));
			Raylib.DrawTexturePro(i.Sprite, source, dest, origin, i.Rotation, c1);
		}

		if (string.IsNullOrWhiteSpace(i.Text))
			return;

		var font = Assets.Instance.GetFont(i.FontName);
		var fontSize = i.FontSize;
		var c2 = new Color(i.Tint.R, i.Tint.G, i.Tint.B, (byte)Math.Clamp(i.Tint.A * i.Opacity, 0f, 255f));
		DrawMultilineText(font, i.Text, new Vector2(drawX, drawY), fontSize, 1f, c2, i.TextHAlign, i.TextVAlign);
	}

	private void DrawItem3D(RenderData3D i, float alpha)
	{
		if (i.Model.MeshCount == 0)
			return;

		i.UpdateAnimation(Raylib.GetFrameTime());

		var maxDist = 100f;
		var drawX = Math.Abs(i.X - i.prevX) > maxDist ? i.X : i.prevX + (i.X - i.prevX) * alpha;
		var drawY = Math.Abs(i.Y - i.prevY) > maxDist ? i.Y : i.prevY + (i.Y - i.prevY) * alpha;
		var drawZ = Math.Abs(i.Z - i.prevZ) > maxDist ? i.Z : i.prevZ + (i.Z - i.prevZ) * alpha;

		var pos = new Vector3(drawX, drawZ, drawY);
		var tint = new Color(i.Tint.R, i.Tint.G, i.Tint.B, (byte)Math.Clamp(i.Tint.A * i.Opacity, 0f, 255f));
		var scaleVec = new Vector3(i.Scale, i.Scale, i.Scale);

		Shader? prev = null;
		bool overrideShader = i.Shader.Id != 0;

		unsafe
		{
			if (overrideShader)
			{
				for (int m = 0; m < i.Model.MaterialCount; m++)
					i.Model.Materials[m].Shader = i.Shader;
			}


			if (Math.Abs(i.Rotation) > 0.001f)
				Raylib.DrawModelEx(i.Model, pos, new Vector3(0f, 1f, 0f), i.Rotation, scaleVec, tint);
			else
				Raylib.DrawModel(i.Model, pos, i.Scale, tint);

			if (overrideShader)
			{
				var def = Raylib.LoadMaterialDefault().Shader;
				for (int m = 0; m < i.Model.MaterialCount; m++)
					i.Model.Materials[m].Shader = def;
			}
		}
	}
}

public enum TextHAlign
{
	Left = -1,
	Center = 0,
	Right = 1,
}

public enum TextVAlign
{
	Top = -1,
	Middle = 0,
	Bottom = 1,
}

public class RenderData : IDisposable
{
	public const int DefaultTileSize = 16;

	public int ID;
	public bool Disabled;
	public bool IsClickable;

	public float X;
	public float Y;
	public float prevX, prevY;
	public float ScaleX = 1;
	public float ScaleY = 1;
	public float Rotation = 0; // degrees
	public string Text;
	public TextHAlign TextHAlign = TextHAlign.Center;
	public TextVAlign TextVAlign = TextVAlign.Middle;
	public string Group = "";
	public float Opacity = 1;
	public Color Tint = Color.White;
	public bool World = false;

	public string SpriteID;
	public Texture2D Sprite { get; private set; }

	public int TileIndex = -1;
	public int FontSize = 14;
	public string FontName = "";

	public float OriginX = 0.5f;
	public float OriginY = 0.5f;

	private int _depth;
	public int Depth
	{
		get => _depth;
		set
		{
			if (_depth == value)
				return;

			_depth = value;
			Renderer.Instance?.SortRenderers();
		}
	}

	public List<TweenBase> activeTweens = new();

	public void Sync()
	{
		if (string.IsNullOrEmpty(SpriteID))
		{
			Sprite = default;
			return;
		}

		Sprite = Assets.Instance.GetSprite(SpriteID);
	}

	public void Dispose()
	{
		foreach (var i in activeTweens)
		{
			TweenManager.Remove(i);
		}
	}
}
public class RenderData3D : IDisposable
{
	public int ID;
	public bool Disabled;

	public float X;
	public float Y;
	public float Z;
	public float prevX, prevY, prevZ;

	public float Scale = 1f;
	public float Rotation; //degrees around Y (up)

	public string ModelID;
	public Model Model { get; private set; }

	public string Group = "";
	public float Opacity = 1;
	public Color Tint = Color.White;

	public List<TweenBase> activeTweens = new();

	public bool AnimPlaying { get; private set; }
	public bool AnimLooping { get; private set; } = true;
	public float AnimFrame { get; private set; }
	public float AnimSpeed { get; set; } = 1f;
	public string AnimName { get; private set; } = "";
	private ModelAnimation currentAnim;

	public string ShaderID;
	public Shader Shader { get; private set; }

	public void Sync()
	{
		if (string.IsNullOrEmpty(ShaderID))
			Shader = default;
		else
			Shader = Assets.Instance.GetShader(ShaderID);

		if (string.IsNullOrEmpty(ModelID))
		{
			Model = default;
			StopAnimation();
			return;
		}

		Model = Assets.Instance.GetModel(ModelID);

		if (!string.IsNullOrEmpty(AnimName) &&
			Assets.Instance.TryGetModelAnimation(ModelID, AnimName, out var anim) &&
			(Model.MeshCount == 0 || Raylib.IsModelAnimationValid(Model, anim)))
		{
			currentAnim = anim;
			if (AnimPlaying || AnimFrame > 0f)
				Raylib.UpdateModelAnimation(Model, currentAnim, AnimFrame);
		}
	}

	public void PlayAnimation(string animName, bool looping = true)
	{
		if (string.IsNullOrWhiteSpace(animName))
		{
			StopAnimation();
			return;
		}

		if (string.IsNullOrEmpty(ModelID))
			throw new InvalidOperationException($"RenderData3D '{ID}' has no model assigned.");

		if (!Assets.Instance.TryGetModelAnimation(ModelID, animName, out var anim))
		{
			var available = string.Join(", ", Assets.Instance.GetModelAnimationNames(ModelID));
			throw new InvalidOperationException(
				$"Animation '{animName}' not found on model '{ModelID}'. Available: [{available}]");
		}

		if (Model.MeshCount > 0 && !Raylib.IsModelAnimationValid(Model, anim))
			throw new InvalidOperationException(
				$"Animation '{animName}' skeleton does not match model '{ModelID}'.");

		currentAnim = anim;
		AnimName = anim.NameToString();
		AnimLooping = looping;
		AnimFrame = 0f;
		AnimPlaying = true;
		Raylib.UpdateModelAnimation(Model, currentAnim, AnimFrame);
	}

	public void StopAnimation()
	{
		AnimPlaying = false;
		AnimName = "";
		AnimFrame = 0f;
		currentAnim = default;
	}

	public void UpdateAnimation(float deltaTime)
	{
		if (!AnimPlaying || currentAnim.KeyFrameCount <= 0 || Model.MeshCount == 0)
			return;

		AnimFrame += Math.Max(0f, deltaTime) * 60f * AnimSpeed;

		var frameCount = currentAnim.KeyFrameCount;
		if (AnimFrame >= frameCount)
		{
			if (AnimLooping)
			{
				AnimFrame %= frameCount;
			}
			else
			{
				AnimFrame = Math.Max(0, frameCount - 1);
				AnimPlaying = false;
			}
		}

		Raylib.UpdateModelAnimation(Model, currentAnim, AnimFrame);
	}

	public void Dispose()
	{
		foreach (var i in activeTweens)
		{
			TweenManager.Remove(i);
		}
	}
}
