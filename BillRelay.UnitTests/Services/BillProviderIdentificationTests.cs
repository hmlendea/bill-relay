using MimeKit;

using NUnit.Framework;

using BillRelay.Services;

namespace BillRelay.UnitTests.Services
{
    [TestFixture]
    public sealed class BillProviderIdentificationTests
    {
        [TestCase("Vodafone", "VDF123456789.pdf", "application/pdf", true)]
        [TestCase("Electrica Furnizare", "DII0P123456789.pdf", "application/pdf", true)]
        [TestCase("E-bloc", "Nota de plat\u0103.pdf", "application/pdf", true)]
        [TestCase("Hidroelectrica", "FX-26112329894.PDF", "application/pdf", true)]
        [TestCase("E.ON", "E.ON_Factura_12345.pdf", "application/pdf", true)]
        [TestCase("E.ON", "factura_eon_2026.pdf", "application/pdf", true)]
        [TestCase("Vodafone", "terms.pdf", "application/pdf", false)]
        [TestCase("Vodafone", "VDF123.pdf.exe", "application/pdf", false)]
        [TestCase("Vodafone", "VDF123.pdf", "image/png", false)]
        [TestCase("Electrica Furnizare", "VDF123.pdf", "application/pdf", false)]
        [TestCase("Unknown", "invoice.pdf", "application/pdf", false)]
        [TestCase("E-bloc", "", "application/pdf", false)]
        public void GivenAnAttachment_WhenClassifyingItsName_ThenOnlyProviderBillNamesAreAccepted(
            string providerName,
            string fileName,
            string mimeType,
            bool isExpectedBill)
        {
            using MimePart attachment = new(mimeType) { FileName = fileName };

            Assert.That(
                BillProviderIdentification.IsBillAttachment(attachment, providerName),
                Is.EqualTo(isExpectedBill));
        }

        [TestCase("Factura ta Vodafone a fost emisa", "https://www.vodafone.ro/bills", "Vodafone")]
        [TestCase("Factura ta a fost emisa", "https://info.electricafurnizare.ro/", "Electrica Furnizare")]
        [TestCase("\u00centre\u0163inere August 2026", "https://www.e-bloc.ro/", "E-bloc")]
        [TestCase("INTRETINERE August 2026", "https://WWW.E-BLOC.RO/", "E-bloc")]
        [TestCase("Factura Hidroelectrica Test", "", "Hidroelectrica")]
        [TestCase("Factura", "https://www.hidroelectrica.ro/", "Hidroelectrica")]
        [TestCase("Factura ta E.ON a fost emis\u0103", "https://www.eon.ro/descarcare-factura?ac=002103941994", "E.ON")]
        [TestCase("Factura E.ON", "https://noutati.myline-eon.ro/click/12345", "E.ON")]
        [TestCase("Factura E.ON", "https://myline-eon.ro/some-link", "E.ON")]
        public void GivenAForwardedBill_WhenIdentifyingItsProvider_ThenTheLinkedProviderIsReturned(
            string subject,
            string address,
            string expectedProvider)
        {
            using MimeMessage message = BuildMessage(subject, address);

            Assert.That(
                BillProviderIdentification.IdentifyProvider(message),
                Is.EqualTo(expectedProvider));
        }

        [TestCase("Newsletter", "https://www.vodafone.ro/")]
        [TestCase("Factura", "https://vodafone.ro.example.com/")]
        [TestCase("Factura", "https://example.com/vodafone.ro")]
        [TestCase("Factura", "https://[invalid")]
        [TestCase("Factura", "https://vodafone.ro/ https://myelectrica.ro/")]
        [TestCase("Factura", "https://eon.ro.example.com/")]
        [TestCase("Factura", "https://example.com/eon.ro")]
        [TestCase("Factura", "https://myline-eon.ro.example.com/")]
        public void GivenUnreliableProviderEvidence_WhenIdentifyingItsProvider_ThenNoProviderIsReturned(
            string subject,
            string body)
        {
            using MimeMessage message = BuildMessage(subject, body);

            Assert.That(BillProviderIdentification.IdentifyProvider(message), Is.Null);
        }

        [TestCase("Factura", "", "no-reply@vodafone.ro", "Vodafone")]
        [TestCase("Factura", "", "invoices@eon.ro", "E.ON")]
        [TestCase("Factura", "", "billing@mail.myline-eon.ro", "E.ON")]
        [TestCase("Factura", "", "contact@myelectrica.ro", "Electrica Furnizare")]
        [TestCase("Factura", "", "office@e-bloc.ro", "E-bloc")]
        public void GivenABillSenderDomain_WhenIdentifyingItsProvider_ThenTheSenderProviderIsReturned(
            string subject,
            string body,
            string senderAddress,
            string expectedProvider)
        {
            using MimeMessage message = BuildMessage(subject, body, senderAddress);

            Assert.That(
                BillProviderIdentification.IdentifyProvider(message),
                Is.EqualTo(expectedProvider));
        }

        [TestCase("Factura", "https://www.example.com/ https://www.example.org/bills")]
        [TestCase("Factura", "Niciun link aici.")]
        public void GivenNoIdentifiableProvider_WhenIdentifyingItsProvider_ThenNoProviderIsReturned(
            string subject,
            string body)
        {
            using MimeMessage message = BuildMessage(subject, body, "alias@example.com");

            Assert.That(BillProviderIdentification.IdentifyProvider(message), Is.Null);
        }

        [TestCase("Factura ta Vodafone a fost emisa", "https://www.vodafone.ro/", "invoices@eon.ro", null)]
        [TestCase("Factura ta Vodafone a fost emisa", "https://www.vodafone.ro/", "no-reply@vodafone.ro", "Vodafone")]
        public void GivenConflictingProviderEvidence_WhenIdentifyingItsProvider_ThenTheResultFollowsTheDistinctProviders(
            string subject,
            string body,
            string senderAddress,
            string? expectedProvider)
        {
            using MimeMessage message = BuildMessage(subject, body, senderAddress);

            Assert.That(
                BillProviderIdentification.IdentifyProvider(message),
                Is.EqualTo(expectedProvider));
        }

        [TestCase("Newsletter")]
        [TestCase("Payment reminder")]
        public void GivenANonBillingSubject_WhenIdentifyingItsProvider_ThenNoProviderIsReturned(
            string subject)
        {
            using MimeMessage message = BuildMessage(subject, "https://www.vodafone.ro/", "no-reply@vodafone.ro");

            Assert.That(BillProviderIdentification.IdentifyProvider(message), Is.Null);
        }

        [Test]
        public void GivenAMessageWithoutASubject_WhenIdentifyingItsProvider_ThenNoProviderIsReturned()
        {
            using MimeMessage message = BuildMessage(null, "https://www.vodafone.ro/", "no-reply@vodafone.ro");

            Assert.That(BillProviderIdentification.IdentifyProvider(message), Is.Null);
        }

        private static MimeMessage BuildMessage(string? subject, string body, string senderAddress = "alias@example.com")
        {
            MimeMessage message = new()
            {
                Body = new TextPart("html") { Text = body }
            };
            if (subject is not null)
            {
                message.Subject = subject;
            }
            message.From.Add(new MailboxAddress("DummyUser", senderAddress));

            return message;
        }
    }
}