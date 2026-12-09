[![Donate](https://img.shields.io/badge/-%E2%99%A5%20Donate-%23ff69b4)](https://hmlendea.go.ro/funding)
[![Latest Release](https://img.shields.io/github/v/release/hmlendea/bill-relay)](https://github.com/hmlendea/bill-relay/releases/latest)
[![Build Status](https://github.com/hmlendea/bill-relay/actions/workflows/dotnet.yml/badge.svg)](https://github.com/hmlendea/bill-relay/actions/workflows/dotnet.yml)
[![Security Scan](https://github.com/hmlendea/bill-relay/actions/workflows/security.yml/badge.svg)](https://github.com/hmlendea/bill-relay/actions/workflows/security.yml)
[![License](https://img.shields.io/github/license/hmlendea/bill-relay)](https://github.com/hmlendea/bill-relay/blob/master/LICENSE)

# Bill Relay

Bill Relay is a .NET 10 worker service that monitors an IMAP inbox for supported utility bills, validates their PDF attachments, saves them locally, and forwards them through the NuciNotifications API.

## 📑 Table of Contents

- [Capabilities](#capabilities)
- [Use Cases](#use-cases)
- [Usage](#usage)
- [Known Limitations](#known-limitations)
- [Installation](#installation)
  - [Installation from Source](#installation-from-source)
  - [Verification](#verification)
- [Configuration](#configuration)
  - [Configuration Files](#configuration-files)
  - [Settings](#settings)
  - [Environment Variables](#environment-variables)
- [Integrations](#integrations)
- [Authentication and Authorisation](#authentication-and-authorisation)
- [Privacy and Data](#privacy-and-data)
- [Development](#development)
  - [Requirements](#requirements)
  - [Setup](#setup)
  - [Build](#build)
  - [Run](#run)
  - [Test](#test)
  - [Release](#release)
  - [Dependencies](#dependencies)
- [GitHub Actions](#github-actions)
- [Project Structure](#project-structure)
  - [Projects and Packages](#projects-and-packages)
- [Architecture](#architecture)
- [Deployment](#deployment)
- [Contributing](#contributing)
- [Security](#security)
- [Code of Conduct](#code-of-conduct)
- [Project Engagement](#project-engagement)
- [License](#license)

## ✨ Capabilities

- Monitors an IMAP mailbox for recent messages.
- Identifies Vodafone, Electrica Furnizare, E-bloc, and Hidroelectrica bills.
- Validates provider-specific PDF filenames, MIME type, size, and PDF signature.
- Saves validated attachments to the configured download directory.
- Forwards validated bills through NuciNotifications.
- Persists IMAP and delivery checkpoints to avoid repeated processing after restart.

## 🎯 Use Cases

- **Personal bill forwarding:** Collect utility invoices in one inbox and forward validated PDFs to a configured recipient.
- **Self-hosted automation:** Run the worker as a locally controlled background service with file-based state.

## 🚀 Usage

Configure `BillRelay/appsettings.json`, then run the worker from the repository root:

```bash
dotnet run --project BillRelay
```

The worker polls the configured mailbox, processes messages newer than the effective checkpoint and age cutoff, and forwards matching attachments.

## ⚠️ Known Limitations

- Polling is used instead of IMAP `IDLE`; new messages are detected on the configured interval.
- Only the providers and attachment filename patterns implemented in `BillProviderIdentification` are supported.
- The service relies on the external NuciNotifications API and its configured SMTP delivery path.

## 📦 Installation

[![Obtain it from GitHub](https://raw.githubusercontent.com/hmlendea/readme-assets/master/badges/stores/github.png)](https://github.com/hmlendea/bill-relay/releases)

### Installation from Source

The repository currently provides source-based installation only:

```bash
dotnet restore BillRelay.slnx
dotnet build BillRelay.slnx
```

### Verification

Run the test suite after installation:

```bash
dotnet test
```

## ⚙️ Configuration

Runtime configuration is loaded from `BillRelay/appsettings.json` in the application output directory. Environment variables are also loaded and can override configuration values.

### Configuration Files

| File | Scope | Purpose |
|------|-------|---------|
| `BillRelay/appsettings.json` | Runtime | IMAP, polling, filters, attachment, storage, delivery, and notification settings. |
| `email-template.xml` | Runtime | Subject and body template for forwarded bill emails. |

### Settings

The subsequent settings are recognised:

| Section | Key | Type | Default | Required | Description |
|---------|-----|------|---------|----------|-------------|
| `delivery` | `recipients` | string[] | — | Yes | Destination email addresses. |
| `delivery` | `senderName` | string | `BillRelay` | No | Display name used for forwarded email. |
| `delivery` | `templatePath` | string | `email-template.xml` | Yes | Forwarded-email XML template path. |
| `imap` | `server`, `port`, `mailbox`, `username`, `password` | string/integer | — | Yes | IMAP connection settings. |
| `imap` | `useSsl`, `validateCertificates` | boolean | `true` | No | TLS and certificate-validation settings. |
| `polling` | `intervalSeconds` | integer | `300` | Yes | Mailbox polling interval. |
| `polling` | `maximumEmailAgeDays` | integer | `30` | Yes | Maximum message age to inspect. |
| `polling` | `initialProcessingDate` | date/time or null | `null` | No | Optional lower bound for initial processing. |
| `filters` | `providers` | string array | — | Yes | Enabled bill providers. |
| `attachments` | `permittedMimeTypes` | string array | `application/pdf` | Yes | Allowed attachment MIME types. |
| `attachments` | `maxSizeBytes` | integer | `25000000` | Yes | Maximum decoded attachment size. |
| `storage` | `downloadDirectory`, `stateFilePath` | string | — | Yes | Download and checkpoint locations. |
| `nuciNotificationsSettings` | `baseUrl`, `apiKey`, `hmacSharedSecretKey` | string | — | Yes | NuciNotifications API connection and authentication settings. |

### Environment Variables

Environment variables are loaded by the host configuration system. Use them for deployment secrets instead of committing credentials to `appsettings.json`.

| Variable | Required | Default | Description |
|----------|----------|---------|-------------|
| Configuration-path environment variables | As applicable | — | Override matching configuration keys using the .NET configuration environment-variable convention. |

## 🔌 Integrations

| Integration | Compatibility | Purpose | Required |
|-------------|---------------|---------|----------|
| IMAP server | IMAP over TLS | Reads messages from the configured mailbox. | Yes |
| NuciNotifications API | `NuciNotifications.Client` 1.2.0 | Sends forwarded emails and attachments. | Yes |
| SMTP server behind NuciNotifications | Configured by the API | Delivers forwarded messages to the recipient. | Yes |

## 🔐 Authentication and Authorisation

Bill Relay authenticates to the IMAP server with the configured mailbox credentials and authenticates to NuciNotifications with an API key and HMAC shared secret. Do not commit these values to the repository.

## 🛡️ Privacy and Data

Bill Relay processes email metadata and invoice attachments from the configured mailbox, stores validated files locally, and transmits forwarded attachments to NuciNotifications for delivery. The service persists checkpoint and delivery state so messages and attachments are not repeatedly processed.

For the detailed description of how the application handles privacy and personal data, see [PRIVACY.md](./PRIVACY.md).

| Data | Purpose | Storage | Retention | Optional |
|------|---------|---------|-----------|----------|
| Email metadata | Provider and bill identification | Process memory and logs | Runtime-dependent | No |
| Invoice PDF attachments | Local saving and forwarding | `storage.downloadDirectory` and NuciNotifications | Controlled by retention settings and external mail systems | No |
| Processing state | Deduplication and restart recovery | `storage.stateFilePath` and its checkpoint file | Controlled by retention settings | No |

## 🛠️ Development

### Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Setup

Restore the solution dependencies:

```bash
dotnet restore BillRelay.slnx
```

Configure local IMAP and NuciNotifications values without committing secrets.

### Build

```bash
dotnet build BillRelay.slnx
```

### Run

```bash
dotnet run --project BillRelay
```

### Test

```bash
dotnet test
```

The integration test that validates local `.eml` samples can be enabled with:

```bash
BILLRELAY_EXAMPLE_DIRECTORY="/path/to/email-samples" dotnet test BillRelay.IntegrationTests/BillRelay.IntegrationTests.csproj
```

### Release

Releases are published through the [GitHub Release](https://github.com/hmlendea/bill-relay/blob/master/.github/workflows/github-release.yml) workflow. Publishing a GitHub release triggers the workflow, which builds the versioned `bill-relay_<version>_<runtime>.zip` archives for every supported runtime and attaches them to the release.

To publish a new release:

1. Determine the version from the GitHub tag (for example `v1.2.0`, published as `1.2.0`).
2. Create and push a tag for the release.
3. Publish a GitHub release for that tag.

The workflow downloads and executes the external helper script from `https://raw.githubusercontent.com/hmlendea/dotnet-release-scripts/refs/heads/master/dotnet/10.0.sh` to build the artefacts.

### Dependencies

| Package | Version | Scope | Purpose |
|---------|---------|-------|---------|
| MailKit | 5.0.0 | Runtime | IMAP access. |
| MimeKit | 5.0.0 | Runtime | MIME message and attachment parsing. |
| NuciDAL | 4.3.0 | Runtime | File-backed state persistence. |
| NuciLog and NuciLog.Core | 1.2.3 / 3.1.1 | Runtime | Structured logging. |
| NuciNotifications.Client | 1.2.0 | Runtime | Forwarded email delivery. |

## ⚙️ GitHub Actions

| Workflow | Purpose | What it does |
|----------|---------|--------------|
| [dotnet.yml](https://github.com/hmlendea/bill-relay/blob/master/.github/workflows/dotnet.yml) | Validate the .NET solution | Derives the .NET version from the project, restores dependencies, builds the solution, and runs tests. |
| [github-release.yml](https://github.com/hmlendea/bill-relay/blob/master/.github/workflows/github-release.yml) | Package and publish release assets | On a published release, builds the versioned runtime archives and attaches them to the GitHub release. |
| [security.yml](https://github.com/hmlendea/bill-relay/blob/master/.github/workflows/security.yml) | Security scanning | Checks for vulnerable packages and runs CodeQL static analysis. |

## 🗂️ Project Structure

The solution contains the executable service and separate unit, integration, and architecture test projects.

### Projects and Packages

| Project | Type | Purpose |
|---------|------|---------|
| `BillRelay` | .NET executable | IMAP polling, bill identification, validation, persistence, and delivery. |
| `BillRelay.UnitTests` | NUnit test project | Unit coverage for processing and configuration behavior. |
| `BillRelay.IntegrationTests` | NUnit test project | Integration coverage for delivery, persistence, and email samples. |
| `BillRelay.ArchitectureTests` | NUnit test project | Dependency and architecture constraints. |

## 🏗️ Architecture

Bill Relay uses a hosted worker and focused services to poll IMAP, validate and persist bill attachments, and submit email notifications.

See the [architecture documentation](ARCHITECTURE.md) for the system context, principal components, runtime flows, ownership boundaries, dependencies, constraints, and extension points.

See the [documentation index](docs/INDEX.md) for the complete documentation catalogue including component deep-dives, execution flows, configuration reference, testing guide, and troubleshooting.

## 🚢 Deployment

Bill Relay is a self-hosted worker. Publish the solution, provide runtime configuration and secrets through the deployment environment, then run the `BillRelay` executable under the host's service manager.

Persistent files include the configured download directory, state file, and IMAP checkpoint file. Back up or protect them according to the operational requirements of the mailbox and invoice data.

## 🤝 Contributing

You are welcome to submit any suggestion, feedback, or modification to this project.

When doing so, please:
- Maintain cross-platform compatibility
- Submit focused pull requests that conform to the existing code style
- Maintain your branch synchronised with `master`
- Revise the documentation when functionality changes
- Properly test all modifications, including edge cases and error conditions
- Include tests for additional or modified functionality
- Raise a new [issue](https://github.com/hmlendea/bill-relay/issues) for problems or suggestions

See the [contributing guidelines](./CONTRIBUTING.md) for details on how to report issues, suggest enhancements, and submit changes.

## 🔒 Security

Bill Relay documents coordinated vulnerability reporting, supported versions, and security scope for the self-hosted worker.

For information on reporting security vulnerabilities, see [SECURITY.md](./SECURITY.md).

## 📜 Code of Conduct

See the [Code of Conduct](./CODE_OF_CONDUCT.md) for the standards of conduct expected in all project spaces.

## 💝 Project Engagement

Discovered a problem or have a suggestion? [Open an issue](https://github.com/hmlendea/bill-relay/issues)!

If you find this project useful, consider funding it or starring ⭐️ it on GitHub!

[![Donate](https://raw.githubusercontent.com/hmlendea/readme-assets/master/donate_generic.png)](https://hmlendea.go.ro/funding)

## 📄 License

This project is being distributed under the `GNU General Public License, Version 3 or later`.
See [LICENSE](./LICENSE) for additional information.