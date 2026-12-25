using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ncl.Common.Core.Network;
using Xunit;

#pragma warning disable xUnit1051 // Every wait is already bounded by _testTimeout

namespace Ncl.Common.Core.Tests.Network
{
    public class UdpStringClientTests
    {
        // Guards against a regression hanging the test run
        private static readonly TimeSpan _testTimeout = TimeSpan.FromSeconds(5);

        [Fact]
        public async Task ReceiveAsync_WithCancelledToken_ShouldThrowOperationCanceledException()
        {
            using var client = new TestClient();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                client.ReceiveAsync(new CancellationToken(true)).WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task SendAsync_WithCancelledToken_ShouldThrowOperationCanceledException()
        {
            using var client = new TestClient();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                client.SendAsync("message", new CancellationToken(true)).WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task ReceiveAsync_WhenCancelledWhilePending_ShouldThrowOperationCanceledException()
        {
            using var client = new TestClient();
            using var cts = new CancellationTokenSource();
            Task<string> receive = client.ReceiveAsync(cts.Token);

            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => receive.WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task ReceiveAsync_WhenAnotherReceiveIsCancelled_ShouldStillReceiveMessage()
        {
            using var client = new TestClient();
            using var cts = new CancellationTokenSource();
            Task<string> cancelled = client.ReceiveAsync(cts.Token);
            Task<string> other = client.ReceiveAsync(CancellationToken.None);

            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(_testTimeout));
            await SendToAsync(client.BoundPort, "message");

            Assert.Equal("message", await other.WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task ReceiveAsync_AfterTimeout_ShouldKeepSocketAndNotLoseNextMessage()
        {
            using var client = new TestClient();
            int port = client.BoundPort;

            await Assert.ThrowsAsync<TimeoutException>(() =>
                client.ReceiveAsync(CancellationToken.None, 50).WaitAsync(_testTimeout * 2));
            Assert.Equal(port, client.BoundPort);
            await SendToAsync(port, "message");

            // The message must stay visible to callers that poll before receiving
            Assert.True(SpinWait.SpinUntil(() => client.Available > 0, _testTimeout));
            Assert.Equal("message", await client.ReceiveAsync().WaitAsync(_testTimeout));
            Assert.Equal(0, client.Available);
        }

        [Fact]
        public async Task ReceiveAsync_AfterTimeoutAndReconnect_ShouldReceiveOnNewSocket()
        {
            using var client = new TestClient();
            await Assert.ThrowsAsync<TimeoutException>(() =>
                client.ReceiveAsync(CancellationToken.None, 50).WaitAsync(_testTimeout * 2));

            client.ReconnectClient();
            Task<string> receive = client.ReceiveAsync();
            await SendToAsync(client.BoundPort, "message");

            Assert.Equal("message", await receive.WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task ReconnectClient_WithQueuedReceive_ShouldFailItAndLeaveMessageForNewReceive()
        {
            using var client = new TestClient();
            Task<string> active = client.ReceiveAsync();
            Task<string> queued = client.ReceiveAsync();

            client.ReconnectClient();

            Exception activeException = await Record.ExceptionAsync(() => active.WaitAsync(_testTimeout));
            Assert.NotNull(activeException);
            Assert.IsNotType<TimeoutException>(activeException);
            await Assert.ThrowsAsync<ObjectDisposedException>(() => queued.WaitAsync(_testTimeout));
            Task<string> receive = client.ReceiveAsync();
            await SendToAsync(client.BoundPort, "message");
            Assert.Equal("message", await receive.WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task Dispose_WithQueuedReceive_ShouldFailIt()
        {
            var client = new TestClient();
            _ = client.ReceiveAsync();
            Task<string> queued = client.ReceiveAsync();

            client.Dispose();

            await Assert.ThrowsAsync<ObjectDisposedException>(() => queued.WaitAsync(_testTimeout));
        }

        [Fact]
        public async Task SendAndReceive_WithResponse_ShouldReturnResponse()
        {
            using var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            using var client = new TestClient(((IPEndPoint)server.Client.LocalEndPoint).Port);

            Task<string> response = client.SendAndReceive("ping", CancellationToken.None, 5000);
            UdpReceiveResult request = await server.ReceiveAsync().WaitAsync(_testTimeout);
            await SendToAsync(client.BoundPort, "pong");

            Assert.Equal("ping", Encoding.UTF8.GetString(request.Buffer));
            Assert.Equal("pong", await response.WaitAsync(_testTimeout));
        }

        [Fact]
        public void ReconnectClient_WithPort_ShouldBindToGivenPort()
        {
            int port;
            using (var probe = new UdpClient(0))
            {
                port = ((IPEndPoint)probe.Client.LocalEndPoint).Port;
            }

            using var client = new TestClient();

            client.ReconnectClient(port);

            Assert.Equal(port, client.Port);
            Assert.Equal(port, client.BoundPort);
        }

        private static async Task SendToAsync(int port, string message)
        {
            using var sender = new UdpClient();
            byte[] bytes = Encoding.UTF8.GetBytes(message);
            await sender.SendAsync(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, port));
        }

        private class TestClient : UdpStringClient
        {
            public TestClient(int remotePort = 9) : base(IPAddress.Loopback, 0, remotePort)
            {
            }

            public int BoundPort => ((IPEndPoint)UdpClient.Client.LocalEndPoint).Port;
        }
    }
}
