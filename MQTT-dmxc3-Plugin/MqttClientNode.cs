using LumosLIB.Kernel;
using LumosProtobuf;
using LumosProtobuf.Input;
using org.dmxc.lumos.Kernel.Input.v2;
using org.dmxc.lumos.Kernel.Input.v2.Nodes;
using T = LumosLIB.Tools.I18n.DummyT;

namespace MQTT_dmxc3_Plugin
{
    /// <summary>
    /// Receives the messages of a topic from an MQTT broker, while it is enabled
    /// </summary>
    public sealed class MqttClientNode : NodeWithEnable
    {
        public const string TYPE_ID = "MqttClient";
        public const string LEGACY_TYPE_ID = "__MQTT_CLIENT";

        public const string ENABLED_ID = "SV815TDNOF3Z";
        public const string MESSAGE_ID = "19A3SNO5AL8C";

        public const string HOST_ADDRESS_ID = "HostAddress";
        public const string USERNAME_ID = "Username";
        public const string PASSWORD_ID = "Password";
        public const string PORT_ID = "Port";
        public const string TOPIC_ID = "Topic";

        private const int DEFAULT_PORT = 1883;

        private readonly object _subscriptionSync = new object();
        private MqttConnectionSettings? _subscribedSettings;
        private MqttSubscription? _subscription;

        // Known with the first value of the input, when the settings are loaded, too
        private bool _isEnabled;
        private bool _isInGraph;

        private volatile string? _lastMessage;

        public MqttClientNode()
            : base(TYPE_ID, T._("MQTT Client"), ENABLED_ID, GetWrapperCategory(T._("MQTT")), isEnabledByDefault: false)
        {
        }

        private static ParameterCategory GetWrapperCategory(params string[] subs)
        {
            var category = KnownCategories.WRAPPER;
            category.SubCategory = ParameterCategoryTools.FromNames(subs);
            return category;
        }

        protected override void Describe(NodeTypeBuilder builder)
        {
            base.Describe(builder);
            _ = builder.WithLegacyTypeID(LEGACY_TYPE_ID)
                       .AddOutput(MESSAGE_ID, T._("Message"), EWellKnownInputType.String, legacyName: "Message")
                       .AddTextSetting(HOST_ADDRESS_ID, T._("Host address"), "127.0.0.1")
                       .AddTextSetting(USERNAME_ID, T._("Username"))
                       .AddPasswordSetting(PASSWORD_ID, T._("Password"))
                       .AddIntegerSetting(PORT_ID, T._("Port"), DEFAULT_PORT, 1, ushort.MaxValue)
                       .AddTextSetting(TOPIC_ID, T._("Topic"), "/Empty", T._("The wildcards + (one level) and # (all further levels) are allowed"));
        }

        protected override void OnAddedToGraph() => ChangeSubscription(() => _isInGraph = true);

        protected override void OnRemovedFromGraph() => ChangeSubscription(() => _isInGraph = false);

        protected override void DisposeHook() => ChangeSubscription(() => _isInGraph = false);

        protected override void OnInputChanged(INodeInput input)
        {
            if (input.ID == ENABLED_ID)
                ChangeSubscription(() => _isEnabled = IsEnabled);
        }

        protected override void OnSettingChanged(string settingID) => ChangeSubscription(() => { });

        protected override void Process()
        {
            if (_lastMessage is { } message)
                GetOutput(MESSAGE_ID).Value = message;
        }

        /// <summary>
        /// Changes the state of the node and connects to the broker, disconnects or connects with other settings, if this is necessary now
        /// </summary>
        private void ChangeSubscription(Action changeState)
        {
            lock (_subscriptionSync)
            {
                changeState();
                var settings = (_isEnabled && _isInGraph) ? GetConnectionSettings() : null;
                if (settings == _subscribedSettings)
                    return;

                _subscription?.Dispose();
                _subscription = (settings is null) ? null : new MqttSubscription(settings, ShowMessage);
                _subscribedSettings = settings;
            }
        }

        /// <returns>null, if there is nothing to connect to</returns>
        private MqttConnectionSettings? GetConnectionSettings()
        {
            var hostAddress = GetSetting<string>(HOST_ADDRESS_ID);
            var topic = GetSetting<string>(TOPIC_ID);
            if (string.IsNullOrWhiteSpace(hostAddress) || string.IsNullOrWhiteSpace(topic))
                return null;

            return new MqttConnectionSettings(hostAddress, GetSetting<int>(PORT_ID), GetSetting<string>(USERNAME_ID), GetSetting<string>(PASSWORD_ID), topic);
        }

        private void ShowMessage(string message)
        {
            _lastMessage = message;
            RequestProcess();
        }
    }
}
