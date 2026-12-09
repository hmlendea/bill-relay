using System.Text.Json.Serialization;

namespace BillRelay.Configuration
{
    public sealed class DeliverySettings
    {
        [JsonPropertyName("recipients")]
        public string[] Recipients { get; set; } = [];

        [JsonPropertyName("senderName")]
        public string SenderName { get; set; } = "BillRelay";

        [JsonPropertyName("templatePath")]
        public string TemplatePath { get; set; } = "email-template.xml";
    }
}