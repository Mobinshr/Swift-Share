using QRCoder;

namespace SwiftShare;

internal static class WifiInvitationQr
{
    internal static byte[] CreatePng(string invitationPayload)
    {
        if (string.IsNullOrWhiteSpace(invitationPayload))
            throw new ArgumentException("A QR invitation payload is required.", nameof(invitationPayload));

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(invitationPayload, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(12, drawQuietZones: true);
    }
}
