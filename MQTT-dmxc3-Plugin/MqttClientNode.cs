using LumosLIB.Kernel;
using LumosLIB.Tools;
using LumosProtobuf;
using LumosProtobuf.Input;
using T = LumosLIB.Tools.I18n.DummyT;

namespace org.dmxc.lumos.Kernel.Input.v2.Worker
{
    /// <summary>
    /// Receives the messages of a topic from an MQTT broker, while it is enabled
    /// </summary>
    public class MqttClientNode : AbstractNodeWithEnable
    {
        public static readonly string NAME = T._("MQTT Client");
        public static readonly string TYPE = "__MQTT_CLIENT";

        private const string P_HOSTADDRESS = "HostAddress";
        private const string P_USERNAME = "Username";
        private const string P_PASSWORD = "Password";
        private const string P_PORT = "Port";
        private const string P_TOPIC = "Topic";
        private const string P_MESSAGE = "Message";
        private const string MESSAGE_OUTPUT_ID = "19A3SNO5AL8C";
        private const int MIN_PORT = 1;

        private readonly object _subscriptionSync = new object();
        private MqttConnectionSettings _settings = new MqttConnectionSettings("127.0.0.1", 1883, string.Empty, string.Empty, "/Empty");
        private IGraphNodeOutputPort? _messageOutput;
        private MqttSubscription? _subscription;

        // The parameters are loaded, so the node may connect with them
        private bool _isInitialized;

        public MqttClientNode(GraphNodeID id)
            : base(id, TYPE, GetWrapperCategory(T._("MQTT")))
        {
            Name = NAME;
        }

        protected override bool DefaultEnableValue => false;

        protected override string EnabledPortID => "SV815TDNOF3Z";

        public override IReadOnlyCollection<(string, string, bool)> PortNameToIDMapWithoutEnable => new[]
        {
            ( P_MESSAGE, MESSAGE_OUTPUT_ID, false )
        };

        private static ParameterCategory GetWrapperCategory(params string[] subs)
        {
            var category = KnownCategories.WRAPPER;
            category.SubCategory = ParameterCategoryTools.FromNames(subs);
            return category;
        }

        protected override void AddDefaultPortsInternal()
        {
            base.AddDefaultPortsInternal();
            _messageOutput = GetOrAddOutputPort(MESSAGE_OUTPUT_ID, EWellKnownInputType.String, P_MESSAGE);
            _messageOutput.ShortName = T._("Message");
        }

        public override void InitAfterLoadOrCreate(bool load)
        {
            base.InitAfterLoadOrCreate(load);
            _isInitialized = true;
            UpdateSubscription();
        }

        protected override void OnAddedToGraph()
        {
            base.OnAddedToGraph();
            UpdateSubscription();
        }

        protected override void OnRemovedFromGraph()
        {
            base.OnRemovedFromGraph();
            UpdateSubscription();
        }

        protected override void DisposeHook()
        {
            base.DisposeHook();
            UpdateSubscription();
        }

        protected override void EnabledChangedHook()
        {
            base.EnabledChangedHook();
            UpdateSubscription();
        }

        /// <summary>
        /// Closes the current connection and opens one with the current settings, if the node is enabled and part of a graph
        /// </summary>
        private void UpdateSubscription()
        {
            lock (_subscriptionSync)
            {
                _subscription?.Dispose();
                _subscription = (_isInitialized && Enable && (Parent is not null) && !IsDisposed)
                    ? new MqttSubscription(_settings, message => ShowMessage(message))
                    : null;
            }
        }

        private void ShowMessage(string message)
        {
            if (IsDisposed || (_messageOutput is not { } output))
                return;

            output.Value = message;
            OnProcessRequested();
        }

        private bool ChangeSettings(MqttConnectionSettings settings)
        {
            if (settings != _settings)
            {
                _settings = settings;
                UpdateSubscription();
            }

            return true;
        }

        #region Parameters

        protected override IEnumerable<GenericParameter> ParametersInternal
        {
            get
            {
                yield return new GenericParameter(P_HOSTADDRESS, GraphNodeParameters.GraphNodeParameterType, typeof(string)) { DisplayName = T._("Host address") };
                yield return new GenericParameter(P_USERNAME, GraphNodeParameters.GraphNodeParameterType, typeof(string)) { DisplayName = T._("Username") };
                yield return new GenericParameter(P_PASSWORD, GraphNodeParameters.GraphNodeParameterType, typeof(string))
                {
                    DisplayName = T._("Password"),
                    SubType = GenericParameter.PASSWORD_SUB_TYPE
                };
                yield return new GenericParameter(P_PORT, GraphNodeParameters.GraphNodeParameterType, typeof(ushort))
                {
                    DisplayName = T._("Port"),
                    LowerBound = MIN_PORT,
                    UpperBound = (int)ushort.MaxValue
                };
                yield return new GenericParameter(P_TOPIC, GraphNodeParameters.GraphNodeParameterType, typeof(string))
                {
                    DisplayName = T._("Topic"),
                    Description = T._("The wildcards + (one level) and # (all further levels) are allowed")
                };
            }
        }

        protected override object? getParameterInternal(GenericParameter parameter)
        {
            return parameter.Name switch
            {
                P_HOSTADDRESS => _settings.HostAddress,
                P_USERNAME => _settings.Username,
                P_PASSWORD => _settings.Password,
                P_PORT => _settings.Port,
                P_TOPIC => _settings.Topic,
                _ => base.getParameterInternal(parameter)
            };
        }

        protected override bool setParameterInternal(GenericParameter parameter, object value)
        {
            return parameter.Name switch
            {
                P_HOSTADDRESS => (value is string hostAddress) && ChangeSettings(_settings with { HostAddress = hostAddress }),
                P_USERNAME => (value is string username) && ChangeSettings(_settings with { Username = username }),
                P_PASSWORD => (value is string password) && ChangeSettings(_settings with { Password = password }),
                P_PORT => TryConvertToPort(value, out var port) && ChangeSettings(_settings with { Port = port }),
                P_TOPIC => (value is string topic) && ChangeSettings(_settings with { Topic = topic }),
                _ => base.setParameterInternal(parameter, value)
            };
        }

        protected override bool testParameterInternal(GenericParameter parameter, object value)
        {
            return parameter.Name switch
            {
                P_PORT => TryConvertToPort(value, out _),
                P_HOSTADDRESS or P_TOPIC => (value is string text) && !string.IsNullOrWhiteSpace(text),
                P_USERNAME or P_PASSWORD => value is string,
                _ => base.testParameterInternal(parameter, value)
            };
        }

        private static bool TryConvertToPort(object value, out int port) => LumosTools.TryConvertToInt32(value, out port) && (port is >= MIN_PORT and <= ushort.MaxValue);

        #endregion
    }
}
