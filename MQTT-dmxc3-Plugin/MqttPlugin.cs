using org.dmxc.lumos.Kernel.Input.v2;
using org.dmxc.lumos.Kernel.Plugin;

namespace MQTT_dmxc3_Plugin
{
    /// <summary>
    /// Offers the nodes for MQTT in the input assignment
    /// </summary>
    public sealed class MqttPlugin : KernelPluginBase
    {
        public MqttPlugin()
            : base("{0d3a944c-e6ff-4886-becf-f82ca50beee8}", "MQTT-Plugin")
        {
        }

        protected override void initializePlugin()
        {
        }

        protected override void startupPlugin() => InputManager.getInstance().RegisterNode(this, () => new MqttClientNode());

        protected override void shutdownPlugin()
        {
            // The kernel unregisters the nodes itself
        }
    }
}
