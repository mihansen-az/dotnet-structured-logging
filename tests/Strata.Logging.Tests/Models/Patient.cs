using Strata.Logging.Redaction;

namespace Strata.Logging.Tests.Models;

public sealed record Patient(int PatientId, [Pii] string Name, [Phi(Mode = RedactionMode.Partial)] string MemberId, [Secret(Mode = RedactionMode.Omit)] string PortalPassword, string Plan);
