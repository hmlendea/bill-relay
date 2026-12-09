using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Options;

using MimeKit;

using Moq;

using NuciNotifications.Client;
using NuciNotifications.Client.Requests;

using NuciLog.Core;

using NUnit.Framework;

using BillRelay.Configuration;
using BillRelay.Services;

namespace BillRelay.IntegrationTests.Services
{
    [TestFixture]
    public sealed class BillSenderTests
    {
        [TestCase("<EmailTemplate><Subject>Bill {ProviderName}</Subject><Body>From {ProviderName}</Body></EmailTemplate>", true)]
        [TestCase("<EmailTemplate><Body>Missing subject</Body></EmailTemplate>", false)]
        [TestCase("<!DOCTYPE EmailTemplate [<!ENTITY test 'unsafe'>]><EmailTemplate><Subject>&test;</Subject><Body>Bill</Body></EmailTemplate>", false)]
        public async Task GivenAnXmlTemplate_WhenSendingABill_ThenOnlyValidTemplatesReachTheClient(
            string template,
            bool isValidTemplate)
        {
            string templatePath = Path.GetTempFileName();

            try
            {
                await File.WriteAllTextAsync(templatePath, template);
                await VerifyDeliveryAsync(templatePath, isValidTemplate);
            }
            finally
            {
                File.Delete(templatePath);
            }
        }

        private static async Task VerifyDeliveryAsync(string templatePath, bool isValidTemplate)
        {
            List<string> deliveredRecipients = [];
            Mock<INuciNotificationsClient> client = new(MockBehavior.Strict);
            client.Setup(notification => notification.SendEmail(
                "BillRelay",
                It.IsAny<string>(),
                "Bill Vodafone",
                "From Vodafone",
                It.Is<IEnumerable<EmailAttachmentRequest>>(attachments =>
                    string.Equals(attachments.Single().FileName, "bill.pdf", StringComparison.Ordinal) &&
                    string.Equals(
                        attachments.Single().Content,
                        Convert.ToBase64String(Encoding.UTF8.GetBytes("%PDF-test")),
                        StringComparison.Ordinal))))
                .Callback<string, string, string, string, IEnumerable<EmailAttachmentRequest>>(
                    (_, recipient, _, _, _) => deliveredRecipients.Add(recipient))
                .Returns(Task.CompletedTask);
            BillRelaySettings settings = new()
            {
                Delivery = new()
                {
                    Recipients = ["recipient@example.com", "second.recipient@example.com"],
                    TemplatePath = templatePath
                }
            };
            BillSender sender = new(client.Object, Options.Create(settings), Mock.Of<ILogger>());
            using MimePart attachment = new("application/pdf")
            {
                FileName = "bill.pdf",
                Content = new MimeContent(new MemoryStream(Encoding.UTF8.GetBytes("%PDF-test")))
            };

            if (!isValidTemplate)
            {
                Assert.That(async () => await sender.SendAsync(attachment, "Vodafone", CancellationToken.None),
                    Throws.Exception);
                client.VerifyNoOtherCalls();
                Assert.That(deliveredRecipients, Is.Empty);

                return;
            }

            await sender.SendAsync(attachment, "Vodafone", CancellationToken.None);
            client.Verify(
                notification => notification.SendEmail(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<IEnumerable<EmailAttachmentRequest>>()),
                Times.Exactly(settings.Delivery.Recipients.Length));
            Assert.That(deliveredRecipients, Is.EqualTo(settings.Delivery.Recipients));
        }

        [Test]
        public async Task GivenProviderNameWithHtmlCharacters_WhenSendingABill_ThenTheBodyIsHtmlEncoded()
        {
            string templatePath = Path.GetTempFileName();
            await File.WriteAllTextAsync(
                templatePath,
                "<EmailTemplate><Subject>{ProviderName}</Subject><Body>{ProviderName}</Body></EmailTemplate>");
            try
            {
                Mock<INuciNotificationsClient> client = new(MockBehavior.Strict);
                client.Setup(notification => notification.SendEmail(
                        "BillRelay",
                        "recipient@example.com",
                        "<Provider>",
                        "&lt;Provider&gt;",
                        It.IsAny<IEnumerable<EmailAttachmentRequest>>()))
                    .Returns(Task.CompletedTask);
                BillSender sender = new(
                    client.Object,
                    Options.Create(new BillRelaySettings
                    {
                        Delivery = new()
                        {
                            Recipients = ["recipient@example.com"],
                            TemplatePath = templatePath
                        }
                    }),
                    Mock.Of<ILogger>());
                using MimePart attachment = BuildAttachment("bill.pdf", "%PDF-test");

                await sender.SendAsync(attachment, "<Provider>", CancellationToken.None);

                client.VerifyAll();
            }
            finally
            {
                File.Delete(templatePath);
            }
        }

        [Test]
        public void GivenNoRecipients_WhenValidatingConfiguration_ThenTheConfigurationIsRejected()
        {
            string templatePath = Path.GetTempFileName();

            try
            {
                BillRelaySettings settings = new()
                {
                    Delivery = new() { TemplatePath = templatePath }
                };
                BillSender sender = new(
                    Mock.Of<INuciNotificationsClient>(),
                    Options.Create(settings),
                    Mock.Of<ILogger>());

                Assert.That(() => sender.ValidateConfiguration(), Throws.TypeOf<InvalidDataException>());
            }
            finally
            {
                File.Delete(templatePath);
            }
        }

        [Test]
        public async Task GivenAPathLikeAttachmentName_WhenSendingABill_ThenOnlyTheFileNameIsForwarded()
        {
            string templatePath = Path.GetTempFileName();
            await File.WriteAllTextAsync(
                templatePath,
                "<EmailTemplate><Subject>Bill</Subject><Body>Bill</Body></EmailTemplate>");
            try
            {
                Mock<INuciNotificationsClient> client = new(MockBehavior.Strict);
                client.Setup(notification => notification.SendEmail(
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        It.IsAny<string>(),
                        It.Is<IEnumerable<EmailAttachmentRequest>>(attachments =>
                            attachments.Single().FileName == "bill.pdf")))
                    .Returns(Task.CompletedTask);
                BillSender sender = new(
                    client.Object,
                    Options.Create(new BillRelaySettings
                    {
                        Delivery = new()
                        {
                            Recipients = ["recipient@example.com"],
                            TemplatePath = templatePath
                        }
                    }),
                    Mock.Of<ILogger>());
                using MimePart attachment = BuildAttachment("folder\\bill.pdf", "%PDF-test");

                await sender.SendAsync(attachment, "Vodafone", CancellationToken.None);

                client.VerifyAll();
            }
            finally
            {
                File.Delete(templatePath);
            }
        }

        private static MimePart BuildAttachment(string fileName, string content) => new("application/pdf")
        {
            FileName = fileName,
            Content = new MimeContent(new MemoryStream(Encoding.UTF8.GetBytes(content)))
        };
    }
}