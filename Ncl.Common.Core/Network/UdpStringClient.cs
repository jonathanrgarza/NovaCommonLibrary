using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Ncl.Common.Core.Utilities;

namespace Ncl.Common.Core.Network
{
    /// <summary>
    /// Represents a UDP client that sends and receives string messages.
    /// </summary>
    public class UdpStringClient : IDisposable
    {
        private readonly SemaphoreSlim _receiveLock = new SemaphoreSlim(1, 1);

        private Encoding _encoding = Encoding.UTF8;

        // A socket receive can't be cancelled without closing the socket, so a cancelled receive is left
        // pending for the next caller. Only changed while holding the receive lock.
        private PendingReceive _pendingReceive;

        /// <summary>
        /// Initializes a new instance of the <see cref="UdpStringClient"/> class with the specified port.
        /// </summary>
        /// <param name="port">The port number to bind the UDP client to.</param>
        public UdpStringClient(int port)
        {
            UdpClient = new UdpClient(port);
            Port = port;
            RemoteAddress = new IPEndPoint(IPAddress.Any, port);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UdpStringClient"/> class with the specified IP address and port.
        /// </summary>
        /// <param name="ipAddress">The IP address to send UDP messages to.</param>
        /// <param name="port">The port number to bind the UDP client to.</param>
        public UdpStringClient(string ipAddress, int port)
        {
            UdpClient = new UdpClient(port);
            Port = port;
            RemoteAddress = new IPEndPoint(IPAddress.Parse(ipAddress), port);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UdpStringClient"/> class with the specified IP address, port, and remote
        /// port.
        /// </summary>
        /// <param name="ipAddress">The IP address to send UDP messages to.</param>
        /// <param name="port">The port number to bind the UDP client to.</param>
        /// <param name="remotePort">The remote port number to send UDP messages to.</param>
        public UdpStringClient(string ipAddress, int port, int remotePort)
        {
            UdpClient = new UdpClient(port);
            Port = port;
            RemoteAddress = new IPEndPoint(IPAddress.Parse(ipAddress), remotePort);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UdpStringClient"/> class with the specified IP address and port.
        /// </summary>
        /// <param name="ipAddress">The IP address to send UDP messages to.</param>
        /// <param name="port">The port number to bind the UDP client to.</param>
        public UdpStringClient(IPAddress ipAddress, int port)
        {
            UdpClient = new UdpClient(port);
            Port = port;
            RemoteAddress = new IPEndPoint(ipAddress, port);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="UdpStringClient"/> class with the specified IP address, port, and remote
        /// port.
        /// </summary>
        /// <param name="ipAddress">The IP address to send UDP messages to.</param>
        /// <param name="port">The port number to bind the UDP client to.</param>
        /// <param name="remotePort">The remote port number to send UDP messages to.</param>
        public UdpStringClient(IPAddress ipAddress, int port, int remotePort)
        {
            UdpClient = new UdpClient(port);
            Port = port;
            RemoteAddress = new IPEndPoint(ipAddress, remotePort);
        }

        /// <summary>
        /// Gets the port number that the UDP client is bound to.
        /// </summary>
        public int Port { get; private set; }

        /// <summary>
        /// Gets/Sets the remote IP endpoint that the UDP client sends/receives messages.
        /// </summary>
        public IPEndPoint RemoteAddress { get; set; }

        /// <summary>
        /// Gets or sets the encoding used to convert string messages to bytes and vice versa.
        /// </summary>
        public Encoding Encoding
        {
            get => _encoding;
            set
            {
                Guard.AgainstNullArgument(nameof(value), value);
                if (Equals(_encoding, value))
                    return;
                if (value.IsReadOnly)
                {
                    _encoding = value;
                    return;
                }

                _encoding = (Encoding)value.Clone();
            }
        }

        /// <summary>
        /// Gets a value indicating whether the UDP client is active and connected.
        /// </summary>
        public bool IsActive => !IsDisposed && UdpClient.Client.Connected;

        /// <summary>
        /// Gets the number of bytes available to be read from the UDP client.
        /// </summary>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        public int Available
        {
            get
            {
                Guard.AgainstDisposed(IsDisposed);

                // The pending receive may already have taken a message from the socket
                var pending = _pendingReceive;
                int pendingBytes = pending?.Client == UdpClient && pending.Task.Status == TaskStatus.RanToCompletion
                    ? pending.Task.Result.Buffer.Length
                    : 0;
                return pendingBytes + UdpClient.Available;
            }
        }

        /// <summary>
        /// Gets/Sets the disposed state of the instance.
        /// </summary>
        protected bool IsDisposed { get; set; }

        /// <summary>
        /// Gets the underlying <see cref="UdpClient"/> instance used by the <see cref="UdpStringClient"/>.
        /// </summary>
        protected UdpClient UdpClient { get; private set; }

        /// <summary>
        /// Releases all resources used by the <see cref="UdpStringClient"/>.
        /// </summary>
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Sends a string message asynchronously to the remote endpoint.
        /// </summary>
        /// <param name="message">The string message to send.</param>
        /// <returns>A task representing the asynchronous operation. The task result represents the number of bytes sent.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        public virtual async Task<int> SendAsync(string message)
        {
            Guard.AgainstNullArgument(nameof(message), message);
            Guard.AgainstDisposed(IsDisposed);

            byte[] messageBytes = Encoding.GetBytes(message);
            return await UdpClient.SendAsync(messageBytes, messageBytes.Length, RemoteAddress).ConfigureAwait(false);
        }

        /// <summary>
        /// Sends a string message asynchronously to the remote endpoint with the option to cancel the operation and specify a
        /// timeout.
        /// </summary>
        /// <param name="message">The string message to send.</param>
        /// <param name="token">The cancellation token to cancel the operation.</param>
        /// <param name="timeout">The timeout value in milliseconds. Use <see cref="Timeout.Infinite"/> for no timeout.</param>
        /// <returns>A task representing the asynchronous operation. The task result represents the number of bytes sent.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        /// <exception cref="TimeoutException">The operation timed out.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public virtual async Task<int> SendAsync(string message, CancellationToken token,
            int timeout = Timeout.Infinite)
        {
            Guard.AgainstNullArgument(nameof(message), message);
            Guard.AgainstDisposed(IsDisposed);

            byte[] messageBytes = Encoding.GetBytes(message);
            return await RunAsync(async operationToken =>
            {
                var send = UdpClient.SendAsync(messageBytes, messageBytes.Length, RemoteAddress);
                await WaitAsync(send, operationToken).ConfigureAwait(false);
                return await send.ConfigureAwait(false);
            }, token, timeout).ConfigureAwait(false);
        }

        /// <summary>
        /// Receives a string message asynchronously from the UDP client.
        /// </summary>
        /// <returns>A task representing the asynchronous operation. The task result represents the received string message.</returns>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        public virtual async Task<string> ReceiveAsync()
        {
            Guard.AgainstDisposed(IsDisposed);

            return await ReceiveCoreAsync(CancellationToken.None).ConfigureAwait(false);
        }

        /// <summary>
        /// Receives a string message asynchronously from the UDP client with the option to cancel the operation and specify a
        /// timeout.
        /// </summary>
        /// <param name="token">The cancellation token to cancel the operation.</param>
        /// <param name="timeout">The timeout value in milliseconds. Use <see cref="Timeout.Infinite"/> for no timeout.</param>
        /// <returns>A task representing the asynchronous operation. The task result represents the received string message.</returns>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        /// <exception cref="TimeoutException">The operation timed out.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public virtual async Task<string> ReceiveAsync(CancellationToken token, int timeout = Timeout.Infinite)
        {
            Guard.AgainstDisposed(IsDisposed);

            return await RunAsync(ReceiveCoreAsync, token, timeout).ConfigureAwait(false);
        }

        /// <summary>
        /// Sends a string message asynchronously to the remote endpoint and receives a response.
        /// </summary>
        /// <remarks>
        /// Returns the next message received, which isn't matched to the request. After a timeout or cancellation, a late
        /// response can be returned by a later call. <see cref="ReconnectClient()"/> discards responses that have already
        /// arrived; include an identifier in the messages when responses must be matched to requests.
        /// </remarks>
        /// <param name="message">The string message to send.</param>
        /// <param name="token">The cancellation token to cancel the operation.</param>
        /// <param name="timeout">
        /// The timeout value in milliseconds, applied to the send and the receive separately.
        /// Use <see cref="Timeout.Infinite"/> for no timeout.
        /// </param>
        /// <returns>A task representing the asynchronous operation. The task result represents the received string message.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
        /// <exception cref="ObjectDisposedException">The instance is disposed.</exception>
        /// <exception cref="TimeoutException">The operation timed out.</exception>
        /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
        public virtual async Task<string> SendAndReceive(string message, CancellationToken token,
            int timeout = Timeout.Infinite)
        {
            Guard.AgainstNullArgument(nameof(message), message);
            Guard.AgainstDisposed(IsDisposed);

            await SendAsync(message, token, timeout).ConfigureAwait(false);
            return await ReceiveAsync(token, timeout).ConfigureAwait(false);
        }

        /// <summary>
        /// Runs an operation, translating its cancellation into a timeout when the token wasn't the cause.
        /// </summary>
        private static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken token,
            int timeout)
        {
            token.ThrowIfCancellationRequested();

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                if (timeout > 0)
                    cts.CancelAfter(timeout);

                try
                {
                    return await operation(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    token.ThrowIfCancellationRequested();
                    throw new TimeoutException();
                }
            }
        }

        /// <summary>
        /// Waits for a task to complete, without observing its result, or for the token to be cancelled.
        /// </summary>
        private static async Task WaitAsync(Task task, CancellationToken token)
        {
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(task, cancelled.Task).ConfigureAwait(false) != task)
                    throw new OperationCanceledException(token);
            }
        }

        /// <summary>
        /// Receives the next message. Concurrent callers wait their turn, so there is only ever one socket receive.
        /// </summary>
        private async Task<string> ReceiveCoreAsync(CancellationToken token)
        {
            var client = UdpClient;
            await _receiveLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                // A receive from before a reconnect must not take a message from the new socket
                if (client != UdpClient)
                    throw new ObjectDisposedException(nameof(UdpClient), "The client was reconnected.");

                if (_pendingReceive?.Client != client)
                    _pendingReceive = new PendingReceive(client, client.ReceiveAsync());

                var receive = _pendingReceive.Task;
                await WaitAsync(receive, token).ConfigureAwait(false);

                _pendingReceive = null;
                var result = await receive.ConfigureAwait(false);
                return Encoding.GetString(result.Buffer);
            }
            finally
            {
                _receiveLock.Release();
            }
        }

        /// <summary>
        /// Reconnects the UDP client by closing the current client and creating a new instance.
        /// Any receive that is still waiting fails.
        /// </summary>
        public void ReconnectClient()
        {
            UdpClient.Close();
            UdpClient = new UdpClient(Port);
        }

        /// <summary>
        /// Reconnects the UDP client by closing the current client and creating a new instance.
        /// Any receive that is still waiting fails.
        /// </summary>
        /// <param name="port">A new port to use.</param>
        public void ReconnectClient(int port)
        {
            UdpClient.Close();
            UdpClient = new UdpClient(port);
            Port = port;
        }

        /// <summary>
        /// Releases the unmanaged resources used by the <see cref="UdpStringClient"/> and optionally releases the managed
        /// resources.
        /// </summary>
        /// <param name="disposing">A value indicating whether the method is called from the <see cref="Dispose"/> method.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (IsDisposed)
                return;

            if (disposing)
            {
                UdpClient.Dispose();
            }

            IsDisposed = true;
        }

        private sealed class PendingReceive
        {
            public PendingReceive(UdpClient client, Task<UdpReceiveResult> task)
            {
                Client = client;
                Task = task;
            }

            public UdpClient Client { get; }

            public Task<UdpReceiveResult> Task { get; }
        }
    }
}