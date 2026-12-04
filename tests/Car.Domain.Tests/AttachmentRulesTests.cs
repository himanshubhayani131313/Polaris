using Car.Domain.Attachments;

namespace Car.Domain.Tests;

public class AttachmentRulesTests
{
    [Fact]
    public void Rejects_a_file_over_25_mb()
    {
        var reason = AttachmentRules.RejectionReason("photo.jpg", AttachmentRules.MaxBytes + 1, 0, [0xFF, 0xD8, 0xFF]);
        Assert.Equal("Each file must be 25 MB or smaller.", reason);
    }

    [Fact]
    public void Rejects_an_exe_renamed_to_pdf()
    {
        var reason = AttachmentRules.RejectionReason("payload.pdf", 128, 0, [0x4D, 0x5A, 0x90, 0x00]);
        Assert.Equal("The file content does not match its extension.", reason);
    }

    [Fact]
    public void Accepts_a_jpeg()
    {
        var reason = AttachmentRules.RejectionReason("photo.jpg", 128, 0, [0xFF, 0xD8, 0xFF, 0xE0]);
        Assert.Null(reason);
    }
}
