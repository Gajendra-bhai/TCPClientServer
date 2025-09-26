# TCP Client-Server with Encryption

This project is a TCP client-server application for .NET 6.0 that facilitates communication using AES-encrypted messages. The server's command data is loaded dynamically from an external JSON file, and the client receives this configuration upon connecting.

## Features

### Core Functionality

  - ✅ Server listens for client connections on a configurable IP and port.
  - ✅ All communication between the client and server is encrypted using AES.
  - ✅ Server's command data is loaded dynamically from an external `config.json` file.
  - ✅ Client dynamically receives the available commands from the server upon connection.
  - ✅ Server supports handling multiple clients concurrently.

### Communication Protocol

  - ✅ Client sends a `GET_CONFIG` request upon connection to receive available commands.
  - ✅ For commands that return multiple responses, the server first sends a `COUNT:N` message, informing the client exactly how many messages to expect, making the protocol robust against network latency.
  - ✅ Server processes requests in the format "SetX-Key".
  - ✅ Server sends the current time multiple times based on the value retrieved from the configuration.
  - ✅ A 1-second interval is maintained between multiple time responses.
  - ✅ An "EMPTY" response is sent for invalid requests.

### Additional Features

  - ✅ Comprehensive error handling and graceful connection management.
  - ✅ Detailed console logging for debugging and monitoring.
  - ✅ Cross-platform compatibility (.NET 6.0).

## Project Structure

```
TCPClientServer/
├── TCPClientServer.sln          # Visual Studio Solution
├── TCPServer/
│   ├── TCPServer.csproj         # Server project file
│   ├── Program.cs               # Server implementation
│   └── config.json              # Server command configuration
├── TCPClient/
│   ├── TCPClient.csproj         # Client project file
│   └── Program.cs               # Client implementation
└── README.md                    # This file
```

## Setup Instructions

### Prerequisites

  - .NET 6.0 SDK or later
  - Visual Studio 2022 (recommended) or any compatible code editor

### Configuration

1.  In the `TCPServer` project folder, ensure you have a `config.json` file.
2.  In Visual Studio, **right-click** `config.json`, select **Properties**, and set **Copy to Output Directory** to **Copy if newer**. This is a critical step.

### Building the Project

  - **Visual Studio**: Open `TCPClientServer.sln` and build the solution (Build → Build Solution or `Ctrl+Shift+B`).
  - **Command Line**: Navigate to the root folder and run `dotnet build`.

## Running the Application

### Step 1: Start the Server

  - **Visual Studio**: Right-click the `TCPServer` project, select "Set as Startup Project", then press F5 to run.
  - **Command Line**: `dotnet run --project TCPServer`

The server will first load data from `config.json` and then prompt for an IP and Port.

### Step 2: Start the Client

  - **Visual Studio**: Right-click the `TCPClient` project → Debug → Start New Instance.
  - **Command Line** (in a new terminal): `dotnet run --project TCPClient`

The client will connect, download the configuration from the server, and display the available commands.

## Communication Protocol Details

1.  **Handshake**: Upon connecting, the client sends a `GET_CONFIG` request. The server replies with a single JSON string containing all available commands.
2.  **Request**: The client sends a user command (e.g., `SetA-Two`).
3.  **Response**:
      - If the command is **invalid**, the server sends back a single message: `EMPTY`.
      - If the command is **valid** and requires `N` replies, the server first sends a control message `COUNT:N`. It then sends the `N` data messages one by one. This ensures the client receives all data reliably.

## Configuration File (`config.json`)

The server's behavior is controlled by the `config.json` file. You can add, remove, or modify sets and keys without recompiling the code. The structure is as follows:

```json
{
  "SetA": { "One": 1, "Two": 2 },
  "SetB": { "Three": 3, "Four": 4 },
  "SetC": { "Five": 5, "Six": 6 },
  "SetD": { "Seven": 7, "Eight": 8 },
  "SetE": { "Nine": 9, "Ten": 10 }
}
```

## Sample Output

### Server Console:

```
=== TCP Server ===
Loading configuration from config.json...
Configuration loaded successfully.
Enter IP Address (press Enter for localhost):
Enter Port Number (default 8080):
Server started on 127.0.0.1:8080
Waiting for client connections...
Client connected: 127.0.0.1:54321
Received encrypted message from client: ...
Decrypted message: GET_CONFIG
Received config request. Sending server collection.
...
```

### Client Console:

```
=== TCP Client ===
Enter Server IP Address (default: 127.0.0.1):
Enter Server Port (default: 8080):
Connected to server 127.0.0.1:8080
Successfully received configuration from server.

=== Available Options ===
Available sets and keys:
SetA: One(1), Two(2)
SetB: Three(3), Four(4)
...

Enter your request (SetX-Key): SetE-Ten

=== Server Responses ===
Received: 02-09-2025 18:15:01
Received: 02-09-2025 18:15:02
... (10 times total) ...
```