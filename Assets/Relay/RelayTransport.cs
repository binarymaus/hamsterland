using System;
using Mirror;
using Telepathy;
using UnityEngine;

public class RelayTransport : Transport
{
    private Client client; // Telepathy client for connecting to the relay
    public string relayAddress = "127.0.0.1"; // Relay server address
    public int relayPort = 7777; // Relay server port

    public int MaxMessageSize { get; set; } = 65535; // Default max message size

    public override bool Available() => true;

    public override void ClientConnect(string address)
    {
        // The address parameter is used as the lobby ID

        client = new Client(MaxMessageSize);
        client.Connect(relayAddress, relayPort);

        client.OnConnected += () =>
        {
            // Send JOIN_LOBBY message to the relay
            string joinMessage = $"JOIN_LOBBY:{GameInfo.LobbyId}";
            byte[] joinMessageBytes = System.Text.Encoding.UTF8.GetBytes(joinMessage);
            client.Send(new ArraySegment<byte>(joinMessageBytes));

            OnClientConnected.Invoke();
        };

        client.OnData += (ArraySegment<byte> data) =>
        {
            OnClientDataReceived?.Invoke(data, Channels.Reliable);
        };

        client.OnDisconnected += () =>
        {
            Debug.Log("Client disconnected");
            OnClientDisconnected?.Invoke();
        };
    }

    public override void ClientDisconnect()
    {
        Debug.Log("Client disconnecting from relay...");
        client?.Disconnect();
        client = null;
        OnClientDisconnected?.Invoke();
    }

    public override void ClientSend(ArraySegment<byte> segment, int channelId)
    {
        client?.Send(segment);
        OnClientDataSent?.Invoke(segment, channelId);
    }

    public override bool ClientConnected() => client?.Connected ?? false;

    public override void ServerStart()
    {
        // Hosts also connect to the relay as clients
        client = new Client(MaxMessageSize);
        client.Connect(relayAddress, relayPort);
        client.OnConnected += () =>
        {
            // Send REGISTER_HOST message to the relay
            string registerMessage = $"CREATE_LOBBY:{GameInfo.LobbyId}";
            byte[] registerMessageBytes = System.Text.Encoding.UTF8.GetBytes(registerMessage);
            client.Send(new ArraySegment<byte>(registerMessageBytes));
        };

        client.OnData += (ArraySegment<byte> data) =>
        {
            // Extract the client connectionId from the relay's response
            string message = System.Text.Encoding.UTF8.GetString(data.Array, data.Offset, data.Count);
            if (message.StartsWith("JOIN_LOBBY:"))
            {
                string[] parts = message.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[1], out int connectionId))
                {
                    OnServerConnectedWithAddress.Invoke(connectionId, "Relay");
                    Console.WriteLine($"Client connection. Connection ID: {connectionId}");
                }
            }
            else if (message.StartsWith("CLIENT_DISCONNECTED:"))
            {
                string[] parts = message.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[1], out int connectionId))
                {
                    Debug.Log($"Client disconnection message. Connection ID: {connectionId}");
                    OnServerDisconnected?.Invoke(connectionId);
                }
            }
            else
            {

                // Ensure the data is large enough to contain the suffixed int (4 bytes for an int)
                if (data.Count < sizeof(int))
                {
                    Debug.LogError("Received data is too small to contain a connectionId.");
                    return;
                }

                ExtractConnectionId(data, out var connectionId, out var payload);

                // Invoke the OnServerDataReceived with the extracted payload and connectionId
                OnServerDataReceived.Invoke(connectionId, new ArraySegment<byte>(payload), Channels.Reliable);
            }
        };

        client.OnDisconnected += () =>
        {
            ServerStop();
            Debug.Log("Server disconnected from relay");
        };
    }

    private static void ExtractConnectionId(ArraySegment<byte> data, out int connectionId, out byte[] payload)
    {
        // Extract the connectionId from the last 4 bytes
        connectionId = BitConverter.ToInt32(data.Array, data.Offset + data.Count - sizeof(int));

        // Remove the connectionId from the original data
        int payloadLength = data.Count - sizeof(int);
        payload = new byte[payloadLength];
        Buffer.BlockCopy(data.Array, data.Offset, payload, 0, payloadLength);
    }

    public override void ServerEarlyUpdate()
    {
        client?.Tick(100);
    }

    public override void ServerStop()
    {
        client?.Disconnect();
        client = null;
    }

    public override void ServerSend(int connectionId, ArraySegment<byte> data, int channelId)
    {

        var combinedData = AppendConnectionId(connectionId, data);

        Debug.Log($"ServerSend: Sending to {connectionId}");

        // Send the message to the relay
        client?.Send(combinedData);
    }

    private static byte[] AppendConnectionId(int connectionId, ArraySegment<byte> data)
    {
        // Convert connectionId to bytes
        byte[] connectionIdBytes = BitConverter.GetBytes(connectionId);

        // Create a new array to hold the original data and the connectionId bytes
        byte[] combinedData = new byte[data.Count + connectionIdBytes.Length];

        // Copy the original data into the new array
        Buffer.BlockCopy(data.Array, data.Offset, combinedData, 0, data.Count);

        // Append the connectionId bytes to the new array
        Buffer.BlockCopy(connectionIdBytes, 0, combinedData, data.Count, connectionIdBytes.Length);
        return combinedData;
    }

    public override bool ServerActive() => client?.Connected ?? false;

    public override void ServerDisconnect(int connectionId)
    {
        // No-op: The relay handles disconnections
        Debug.Log($"{nameof(ServerDisconnect)}: Server disconnecting client {connectionId}");
        // Tell the relay to disconnect the client
        var removeClientMessage = $"REMOVE_CLIENT:{connectionId}";
        var bytes = System.Text.Encoding.UTF8.GetBytes(removeClientMessage);
        client.Send(new ArraySegment<byte>(bytes));
    }

    public override string ServerGetClientAddress(int connectionId)
    {
        return "Relay"; // Relay doesn't expose client IPs
    }

    public override Uri ServerUri()
    {
        return new Uri($"relay://{relayAddress}:{relayPort}");
    }

    public override int GetMaxPacketSize(int channelId = 0)
    {
        return MaxMessageSize;
    }

    public override void Shutdown()
    {
        // No-op: The relay handles disconnections
    }
}