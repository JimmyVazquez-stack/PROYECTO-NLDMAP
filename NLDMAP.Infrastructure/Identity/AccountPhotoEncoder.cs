using NLDMAP.Application.Accounts;
using NLDMAP.Application.Administration;
using SkiaSharp;

namespace NLDMAP.Infrastructure.Identity;

internal sealed class AccountPhotoEncoder : IAccountPhotoEncoder
{
    private const int MaxPixels = 16_000_000;
    private const int OutputEdge = 512;

    public byte[] Encode(Stream source)
    {
        using var codec = SKCodec.Create(source);
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))
            throw InvalidPhoto();

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > MaxPixels)
            throw new AdministrationException("La foto supera los 16 megapíxeles. Selecciona una más pequeña.");

        using var bitmap = new SKBitmap(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw InvalidPhoto();

        var scale = Math.Min(1, (double)OutputEdge / Math.Max(info.Width, info.Height));
        var width = Math.Max(1, (int)Math.Round(info.Width * scale));
        var height = Math.Max(1, (int)Math.Round(info.Height * scale));
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        using var resized = bitmap.Resize(new SKImageInfo(width, height), sampling) ?? throw InvalidPhoto();
        var swapsAxes = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        using var output = new SKBitmap(swapsAxes ? height : width, swapsAxes ? width : height,
            SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(output);
        canvas.Clear(SKColors.White);
        Orient(canvas, codec.EncodedOrigin, width, height);
        canvas.DrawBitmap(resized, 0, 0, sampling);
        canvas.Flush();

        // Encode fresh pixels so the output does not carry EXIF, GPS or other input metadata.
        using var image = SKImage.FromBitmap(output);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 83) ?? throw InvalidPhoto();
        return jpeg.ToArray();
    }

    private static void Orient(SKCanvas canvas, SKEncodedOrigin origin, int width, int height)
    {
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(width, height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(height, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(height, width);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, width);
                canvas.RotateDegrees(-90);
                break;
        }
    }

    private static AdministrationException InvalidPhoto() => new("Selecciona una foto JPG o PNG que se pueda abrir.");
}
