using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BlockBlast.Features.CloudServices;
using BlockBlast.Features.PlayerIdentity.Integration;
using NUnit.Framework;

namespace BlockBlast.Features.PlayerIdentity.Test
{
    [TestFixture]
    public sealed class IdentityScopedDataCoordinatorTest
    {
        private sealed class TestParticipant : IIdentityScopedDataParticipant
        {
            public string ParticipantName { get; }
            public bool ClearResultSuccess { get; set; } = true;
            public bool ThrowOnRefresh { get; set; } = false;
            public List<string> CallLog { get; }

            public TestParticipant(string name, List<string> log)
            {
                ParticipantName = name;
                CallLog = log;
            }

            public Task<CloudOperationResult<bool>> ClearForIdentityChangeAsync(CancellationToken cancellationToken = default)
            {
                CallLog.Add($"{ParticipantName}.Clear");
                if (!ClearResultSuccess)
                {
                    return Task.FromResult(CloudOperationResult<bool>.Failure(
                        CloudFailureKind.Unknown, false, "CLEAR_FAIL"));
                }

                return Task.FromResult(CloudOperationResult<bool>.Success(true));
            }

            public Task<CloudOperationResult<bool>> RefreshAfterIdentityChangeAsync(CancellationToken cancellationToken = default)
            {
                CallLog.Add($"{ParticipantName}.Refresh");
                if (ThrowOnRefresh)
                {
                    throw new InvalidOperationException("Refresh threw");
                }

                return Task.FromResult(CloudOperationResult<bool>.Success(true));
            }
        }

        [Test]
        public async Task ClearAllAsync_ExecutesParticipantsInExactOrder()
        {
            var log = new List<string>();
            var p1 = new TestParticipant("P1", log);
            var p2 = new TestParticipant("P2", log);

            var coordinator = new IdentityScopedDataCoordinator(new[] { p1, p2 });
            var result = await coordinator.ClearAllAsync();

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(log, Is.EqualTo(new[] { "P1.Clear", "P2.Clear" }));
        }

        [Test]
        public async Task ClearAllAsync_StopsOnFirstFailure()
        {
            var log = new List<string>();
            var p1 = new TestParticipant("P1", log) { ClearResultSuccess = false };
            var p2 = new TestParticipant("P2", log);

            var coordinator = new IdentityScopedDataCoordinator(new[] { p1, p2 });
            var result = await coordinator.ClearAllAsync();

            Assert.That(result.IsSuccess, Is.False);
            Assert.That(log, Is.EqualTo(new[] { "P1.Clear" }));
        }

        [Test]
        public async Task RefreshAllAsync_BestEffortContinuesPastExceptions()
        {
            var log = new List<string>();
            var p1 = new TestParticipant("P1", log) { ThrowOnRefresh = true };
            var p2 = new TestParticipant("P2", log);

            var coordinator = new IdentityScopedDataCoordinator(new[] { p1, p2 });
            await coordinator.RefreshAllAsync();

            Assert.That(log, Is.EqualTo(new[] { "P1.Refresh", "P2.Refresh" }));
        }
    }
}
