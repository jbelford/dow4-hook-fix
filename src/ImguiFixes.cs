using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Bindings;

namespace DoW4HookFix;

/// <summary>
///     Replacements for broken IMGUI functions. Called from the repaired interop assembly, so each must be public and
///     have the same signature as the original, with the instance first if there is one.
/// </summary>
public static class ImguiFixes
{
    private static readonly Dictionary<int, LayoutWindow> LayoutWindows = new();
    private static GUIStyle _spaceStyle;
    private static GUIStyle _textureStyle;

    // The originals of these pass a .NET number where the engine expects a game object, which crashes the game.

    public static GUILayoutOption ExpandWidth(bool expand) => new(GUILayoutOption.Type.stretchWidth, (Il2CppSystem.Object)(expand ? 1 : 0));

    public static GUILayoutOption ExpandHeight(bool expand) => new(GUILayoutOption.Type.stretchHeight, (Il2CppSystem.Object)(expand ? 1 : 0));

    public static GUILayoutOption MinWidth(float minWidth) => new(GUILayoutOption.Type.minWidth, (Il2CppSystem.Object)minWidth);

    public static GUILayoutOption MaxWidth(float maxWidth) => new(GUILayoutOption.Type.maxWidth, (Il2CppSystem.Object)maxWidth);

    public static GUILayoutOption MinHeight(float minHeight) => new(GUILayoutOption.Type.minHeight, (Il2CppSystem.Object)minHeight);

    public static GUILayoutOption MaxHeight(float maxHeight) => new(GUILayoutOption.Type.maxHeight, (Il2CppSystem.Object)maxHeight);

    public static void Space(float pixels)
    {
        if (GUILayoutUtility.current.topLevel.isVertical)
            Reserve(0, pixels, GUILayout.Height(pixels));
        else
            Reserve(pixels, 0, GUILayout.Width(pixels));
    }

    public static void FlexibleSpace()
    {
        var direction = GUILayoutUtility.current.topLevel.isVertical ? GUILayoutOption.Type.stretchHeight : GUILayoutOption.Type.stretchWidth;
        // A large weight, so the space grows before anything else in the group.
        Reserve(0, 0, new GUILayoutOption(direction, (Il2CppSystem.Object)10000));
    }

    private static void Reserve(float width, float height, GUILayoutOption option)
    {
        _spaceStyle ??= new GUIStyle { stretchWidth = false };
        GUILayoutUtility.GetRect(width, height, _spaceStyle, new Il2CppReferenceArray<GUILayoutOption>(new[] { option }));
        if (Event.current.type != EventType.Layout)
            return;

        var entries = GUILayoutUtility.current.topLevel.entries;
        entries[entries.Count - 1].consideredForMargin = false;
    }

    public static Rect GetLast(GUILayoutGroup group)
    {
        var index = group.m_Cursor - 1;
        var entries = group.entries;
        return index >= 0 && index < entries.Count ? entries[index].rect : GUILayoutEntry.kDummyRect;
    }

    /// <summary>
    ///     The engine function for this is missing, so it draws the texture as a style's background. That cannot do
    ///     borders, rounded corners or cropping.
    /// </summary>
    public static void DrawTexture(Rect position, Texture image, ScaleMode scaleMode, bool alphaBlend, float imageAspect,
                                   Color leftColor, Color topColor, Color rightColor, Color bottomColor,
                                   Vector4 borderWidths, Vector4 borderRadiuses, bool drawSmoothCorners)
    {
        if (Event.current.type != EventType.Repaint || image == null || borderWidths != Vector4.zero)
            return;
        var texture = image.TryCast<Texture2D>();
        if (texture == null)
            return;

        if (imageAspect == 0)
            imageAspect = (float)image.width / image.height;
        Rect screen = default, source = default;
        GUI.CalculateScaledTextureRects(position, scaleMode, imageAspect, ref screen, ref source);

        _textureStyle ??= new GUIStyle();
        _textureStyle.normal.background = texture;
        var (color, backgroundColor) = (GUI.color, GUI.backgroundColor);
        GUI.color = leftColor;
        GUI.backgroundColor = Color.white;
        _textureStyle.Draw(screen, false, false, false, false);
        GUI.color = color;
        GUI.backgroundColor = backgroundColor;
    }

    public static int DoButtonGrid(Rect position, int selected, Il2CppReferenceArray<GUIContent> contents,
                                   Il2CppStringArray controlNames, int itemsPerRow, GUIStyle style, GUIStyle firstStyle,
                                   GUIStyle midStyle, GUIStyle lastStyle, GUI.ToolbarButtonSize buttonSize,
                                   Il2CppStructArray<bool> contentsEnabled)
    {
        var count = contents.Length;
        if (count == 0)
            return selected;

        var rows = (count + itemsPerRow - 1) / itemsPerRow;
        var margin = style.margin;
        float gapX = Math.Max(margin.left, margin.right), gapY = Math.Max(margin.top, margin.bottom);
        var width = style.fixedWidth != 0 ? style.fixedWidth : (position.width - gapX * (itemsPerRow - 1)) / itemsPerRow;
        var height = style.fixedHeight != 0 ? style.fixedHeight : (position.height - gapY * (rows - 1)) / rows;

        var result = selected;
        var enabled = GUI.enabled;
        for (var i = 0; i < count; i++)
        {
            var cell = new Rect(position.x + i % itemsPerRow * (width + gapX), position.y + i / itemsPerRow * (height + gapY),
                                width, height);
            var cellStyle = count == 1 ? style : i == 0 ? firstStyle : i == count - 1 ? lastStyle : midStyle;
            if (contentsEnabled != null)
                GUI.enabled = enabled && contentsEnabled[i];
            if (controlNames != null)
                GUI.SetNextControlName(controlNames[i]);
            if (GUI.Toggle(cell, i == selected, contents[i], cellStyle) && i != selected)
                result = i;
        }

        GUI.enabled = enabled;
        return result;
    }

    // Only the string conversion in front of these two is broken. The engine functions still exist.

    public static unsafe void SetNextControlName(string name)
    {
        fixed (char* text = name)
        {
            var span = new ManagedSpanWrapper(text, name?.Length ?? 0);
            GUI.SetNextControlName_Injected(ref span);
        }
    }

    public static unsafe void FocusControl(string name)
    {
        fixed (char* text = name)
        {
            var span = new ManagedSpanWrapper(text, name?.Length ?? 0);
            GUI.FocusControl_Injected(ref span);
        }
    }

    public static Rect DoWindow(int id, Rect screenRect, GUI.WindowFunction func, GUIContent content, GUIStyle style,
                                Il2CppReferenceArray<GUILayoutOption> options)
    {
        if (!LayoutWindows.TryGetValue(id, out var window))
            LayoutWindows[id] = window = new LayoutWindow();
        (window.ScreenRect, window.Content, window.Style, window.Options) = (screenRect, func, style, options);
        return GUI.Window(id, screenRect, window.Draw, content, style);
    }

    /// <summary>
    ///     Prepares the layout of a window before its contents are drawn. Kept per window ID because Unity calls
    ///     <see cref="Draw" /> later, and so that a delegate is not created for every frame.
    /// </summary>
    private sealed class LayoutWindow
    {
        public readonly GUI.WindowFunction Draw;
        public Rect ScreenRect;
        public GUI.WindowFunction Content;
        public GUIStyle Style;
        public Il2CppReferenceArray<GUILayoutOption> Options;

        public LayoutWindow() => Draw = (GUI.WindowFunction)(Action<int>)DrawContent;

        private void DrawContent(int id)
        {
            var group = GUILayoutUtility.current.topLevel;
            if (Event.current.type == EventType.Layout)
            {
                group.resetCoords = true;
                group.rect = ScreenRect;
                if (Options != null)
                    group.ApplyOptions(Options);
                group.isWindow = true;
                group.windowID = id;
                group.style = Style;
            }
            else
                group.ResetCursor();

            Content.Invoke(id);
        }
    }
}
