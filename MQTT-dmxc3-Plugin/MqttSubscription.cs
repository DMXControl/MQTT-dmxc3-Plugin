using LumosLIB.Kernel.Log;
using MQTTnet;
using MQTTnet.Client;

namespace org.dmxc.lumos.Kernel.Input.v2.Worker
{
    /// <summary>
    /// Keeps a connection to a broker, which receives the messages of a topic, until it is disposed.
    /// If the broker is not available or the connection is lost, it connects and subscribes again.
    /// </summary>
    internal sealed class MqttSubscription : IDisposable
    {
        private static readonly ILumosLog log = LumosLogger.getInstance(typeof(MqttSubscription));

        private static readonly TimeSpan CHECK_INTERVAL = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan DISCONNECT_TIMEOUT = TimeSpan.FromSeconds(2);

        private readonly MqttConnectionSettings _settings;
        private readonly Action<string> _messageReceived;
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

        /// <param name="settings">The broker and the topic</param>
        /// <param name="messageReceived">Gets the text of each message, called on any thread</param>
        public MqttSubscription(MqttConnectionSettings settings, Action<string> messageReceived)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _messageReceived = messageReceived ?? throw new ArgumentNullException(nameof(messageReceived));

            var cancellationToken = _cancellation.Token;
            Completion = Task.Run(() => RunAsync(cancellationToken));
        }

        /// <summary>
        /// Completes, as soon as the connection is closed after <see cref="Dispose"/>
        /// </summary>
        public Task Completion { get; }

        /// <summary>
        /// Closes the connection in the background. No message is reported afterwards.
        /// </summary>
        public void Dispose() => _cancellation.Cancel();

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            var factory = new MqttFactory();
            using var client = factory.CreateMqttClient();
            client.ApplicationMessageReceivedAsync += Client_ApplicationMessageReceivedAsync;
            try
            {
                var isFailureLogged = false;
                while (true)
                {
                    if (!client.IsConnected)
                        isFailureLogged = !await TryConnectAsync(factory, client, isFailureLogged, cancellationToken);

                    await Task.Delay(CHECK_INTERVAL, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                log.Debug("Stopped the MQTT connection to {0}", _settings);
            }
            catch (Exception e)
            {
                log.Error("The MQTT connection to {0} has failed", e, _settings);
            }
            finally
            {
                client.ApplicationMessageReceivedAsync -= Client_ApplicationMessageReceivedAsync;
                await DisconnectAsync(client);
            }
        }

        /// <param name="isFailureLogged">The last attempt has failed, too, so another failure does not fill the log</param>
        /// <returns>true, if the client is connected and has subscribed to the topic</returns>
        private async Task<bool> TryConnectAsync(MqttFactory factory, IMqttClient client, bool isFailureLogged, CancellationToken cancellationToken)
        {
            try
            {
                var options = new MqttClientOptionsBuilder().WithTcpServer(_settings.HostAddress, _settings.Port);
                if (!string.IsNullOrEmpty(_settings.Username))
                    options.WithCredentials(_settings.Username, _settings.Password);

                await client.ConnectAsync(options.Build(), cancellationToken);

                // The broker forgets the subscription with the connection
                var subscribeOptions = factory.CreateSubscribeOptionsBuilder().WithTopicFilter(filter => filter.WithTopic(_settings.Topic)).Build();
                var result = await client.SubscribeAsync(subscribeOptions, cancellationToken);
                if (result.Items.FirstOrDefault(item => item.ResultCode > MqttClientSubscribeResultCode.GrantedQoS2) is { } rejected)
                    throw new InvalidOperationException($"The broker has rejected the topic: {rejected.ResultCode}");

                log.Info("Connected to the MQTT broker {0}", _settings);
                return true;
            }
            catch (Exception e) when (!cancellationToken.IsCancellationRequested)
            {
                if (isFailureLogged)
                    log.Debug("Still unable to connect to the MQTT broker {0}: {1}", _settings, e.Message);
                else
                    log.Warn("Unable to connect to the MQTT broker {0}, trying again", e, _settings);

                await DisconnectAsync(client);
                return false;
            }
        }

        private static async Task DisconnectAsync(IMqttClient client)
        {
            if (!client.IsConnected)
                return;

            try
            {
                using var timeout = new CancellationTokenSource(DISCONNECT_TIMEOUT);
                await client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), timeout.Token);
            }
            catch (Exception e)
            {
                log.ErrorOrDebug(e);
            }
        }

        private Task Client_ApplicationMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs args)
        {
            if (!_cancellation.IsCancellationRequested)
                _messageReceived(args.ApplicationMessage.ConvertPayloadToString() ?? string.Empty);

            return Task.CompletedTask;
        }
    }
}
