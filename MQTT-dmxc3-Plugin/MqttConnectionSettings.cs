namespace org.dmxc.lumos.Kernel.Input.v2.Worker
{
    /// <summary>
    /// The broker and the topic, whose messages are received
    /// </summary>
    /// <param name="Username">Empty, if the broker needs no login</param>
    /// <param name="Topic">May contain the wildcards + and #</param>
    internal sealed record MqttConnectionSettings(string HostAddress, int Port, string Username, string Password, string Topic)
    {
        /// <summary>
        /// Without the login, so it does not get into a log
        /// </summary>
        public override string ToString() => $"{HostAddress}:{Port}, topic {Topic}";
    }
}
