using System.Runtime.CompilerServices;

// The Client assembly must never be listed here: presentation only sees read-only views (AC-06).
[assembly: InternalsVisibleTo("GameZombie.Host")]
[assembly: InternalsVisibleTo("GameZombie.Tests.EditMode")]
[assembly: InternalsVisibleTo("GameZombie.Tests.PlayMode")]
