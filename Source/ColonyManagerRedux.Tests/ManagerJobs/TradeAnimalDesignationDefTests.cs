// TradeAnimalDesignationDefTests.cs
// Copyright (c) 2026 Alexander Krivács Schrøder

using DevTools.Testing;

namespace ColonyManagerRedux.Tests;

/// <summary>
/// The icon drawn on animals marked for trade.
/// </summary>
[TestFixture(TestType.MainMenu)]
internal sealed class TradeAnimalDesignationDefTests
{
    // Designation textures are stretched over a whole cell, so the padding in the texture decides
    // how large the icon looks. Vanilla's slaughter, tame and hunt icons fill 0.47 to 0.58 of it.
    private const float MaxIconExtent = 0.7f;

    private const float VisibleAlpha = 0.2f;

    [Test]
    public static void IconTextureIsFound()
    {
        var texture = ManagerDesignationDefOf.CMR_TradeAnimal.iconMat.mainTexture;

        Expect.IsNotNull(texture);
        Expect.ReferencesAreNotEqual(BaseContent.BadTex, texture);
    }

    [Test]
    public static void IconCoversOnlyTheMiddleOfItsCell()
    {
        var bounds = VisibleBounds(ManagerDesignationDefOf.CMR_TradeAnimal.iconMat.mainTexture);

        Expect.IsTrue(bounds.width > 0f && bounds.height > 0f, "The icon is invisible.");
        Expect.IsTrue(
            bounds.width <= MaxIconExtent && bounds.height <= MaxIconExtent,
            $"The icon fills {bounds.width:P0} x {bounds.height:P0} of its cell."
        );
        Expect.IsTrue(
            Mathf.Abs(bounds.center.x - 0.5f) < 0.05f && Mathf.Abs(bounds.center.y - 0.5f) < 0.05f,
            $"The icon is centered on {bounds.center}."
        );
    }

    /// <summary>
    /// The part of the texture that isn't transparent, as fractions of its size.
    /// </summary>
    private static Rect VisibleBounds(Texture texture)
    {
        const int Size = 64;

        // Loaded textures aren't readable by the CPU, so their pixels are read from a copy.
        var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
#pragma warning disable CA2000 // Destroyed below.
        var copy = new Texture2D(Size, Size, TextureFormat.ARGB32, mipChain: false);
#pragma warning restore CA2000
        var previous = RenderTexture.active;
        try
        {
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);

            var visible = Enumerable
                .Range(0, Size * Size)
                .Where(i => copy.GetPixel(i % Size, i / Size).a > VisibleAlpha)
                .ToList();
            return visible.Count == 0
                ? Rect.zero
                : Rect.MinMaxRect(
                    visible.Min(i => i % Size) / (float)Size,
                    visible.Min(i => i / Size) / (float)Size,
                    (visible.Max(i => i % Size) + 1) / (float)Size,
                    (visible.Max(i => i / Size) + 1) / (float)Size
                );
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(copy);
        }
    }
}
