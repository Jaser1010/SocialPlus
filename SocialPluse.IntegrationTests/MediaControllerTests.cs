using FluentAssertions;
using System.Net;
using System.Net.Http.Headers;

namespace SocialPluse.IntegrationTests
{
	public class MediaControllerTests : BaseIntegrationTest
	{
		public MediaControllerTests(SocialPluseApiFactory factory) : base(factory) { }

		[Fact]
		public async Task Upload_WhenValidFile_ShouldReturnUrl()
		{
			// Arrange - Simulate an IFormFile upload payload
			using var content = new MultipartFormDataContent();

			// Create a dummy 10-byte "image"
			var fileBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 };
			var fileContent = new ByteArrayContent(fileBytes);
			fileContent.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("image/jpeg");

			content.Add(fileContent, "file", "test-upload.jpg");

			// Act
			var response = await Client.PostAsync("/api/media/upload", content);

			// Assert
			var responseText = await response.Content.ReadAsStringAsync();

			// If it fails, it will now print EXACTLY why in the test explorer!
			response.IsSuccessStatusCode.Should().BeTrue(
				$"because a valid file was uploaded. API returned: {response.StatusCode} - {responseText}");

			responseText.Should().Contain("url");
		}
	}
}