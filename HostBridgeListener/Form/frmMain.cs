using System;
using System.Drawing;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.IO.Compression;
using System.Buffers;
using HostBridgeListener.Helpers;
using HostBridgeListener.Models;
using HostBridgeListener.Database;
using MySql.Data.MySqlClient;
using HostBridgeListener.Core;
using HostBridgeListener.Managers;

namespace HostBridgeListener
{
    public partial class frmMain : Form
    {
        private int DELAY_TIMEOUT = 0; // 500(ms) 1000(1sec)
        private TcpListener server;
        private BitmapParser parser;
        
        private bool isRunning = false;

        private System.Windows.Forms.Timer uptimeTimer;
        private DateTime startTime;
        private int messageCount = 0;
        private int clientCount = 0;

        private LastInserted mLastInsert;

        const int deadlock_ = 1213;
        const int retryCount = 5;

        private bool hasRestarted = false;

        //string[] searchKeyMap = { "11111111", "22222222" };
        string searchHeaderKey = "3C00000CC4007E04"; // fixed header pattern

        WorkerManager manager = new WorkerManager();
        int line = 1;
        private int activeConnections = 0;
        private int messagesReceivedThisSecond = 0;
        private int messagesProcessed = 0;
        private int workerCount = 40;
        private int diagnosticCount = 0;
        private int transactionCount = 0;
        public int queueCapacity = 10000; // max capacity

        private DateTime lastProactiveUpdate = DateTime.MinValue;

        private void IncrementConnections() => Interlocked.Increment(ref activeConnections);
        private void DecrementConnections() => Interlocked.Decrement(ref activeConnections);
        private void IncrementMessagesPerSecond() => Interlocked.Increment(ref messagesReceivedThisSecond);
        //public void IncrementMessagesProcessed() => Interlocked.Increment(ref messagesProcessed);

        private enum FontSizeMode { Normal, DoubleWidth, DoubleHeight, Double }
        private class ReceiptLine
        {
            public StringBuilder Text { get; set; } = new StringBuilder();
            public StringAlignment Align { get; set; } = StringAlignment.Near;
            public FontSizeMode SizeMode { get; set; } = FontSizeMode.Normal;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;   // WS_EX_COMPOSITED
                //cp.ExStyle |= 0x20; // WS_EX_TRANSPARENT
                return cp;
            }
        }

        public frmMain()
        {
            InitializeComponent();
            
        }

        private async void frmMain_Load(object sender, EventArgs e)
        {
            // -------------------------------------------------------------
            // Load config on startup
            // -------------------------------------------------------------
            ServerSettingManager.LoadServerSetting();

            // Access properties
            string ip = ServerSettingManager.Config.IP;
            int port = ServerSettingManager.Config.Port;

            string baseUrl = ServerSettingManager.GetBaseUrl();
            string endPoint = ServerSettingManager.GetEndPoint();

            // Build full URL
            string apiUrl = ServerSettingManager.GetFullUrl();
            
            txtServerIP.Text = ip;
            txtServerPort.Text = port.ToString();

            txtBaseUrl.Text = baseUrl;
            txtEndPoint.Text = endPoint;

            // -------------------------------------------------------------
            // Load database config on startup
            // -------------------------------------------------------------
            DatabaseSettingManager.LoadDatabaseSetting();

            // Access config
            string host = DatabaseSettingManager.Config.Connection.Host;
            int maxPool = DatabaseSettingManager.Config.PoolSettings.MaxPoolSize;

            // Get connection string
            string connStr = DatabaseSettingManager.GetConnectionString();
            Console.WriteLine(connStr);

            int timeout = DatabaseSettingManager.Config.Connection.ConnectionTimeout;
            Console.WriteLine($"Connection Timeout: {timeout}");

            txtDbName.Text  = DatabaseSettingManager.Config.Connection.Database;
            txtDbUserName.Text = DatabaseSettingManager.Config.Connection.Username;
            txtDbPassword.Text = DatabaseSettingManager.Config.Connection.Password;
            txtDbPort.Text = DatabaseSettingManager.Config.Connection.Port.ToString();
            txtDbConnTimeout.Text = DatabaseSettingManager.Config.Connection.ConnectionTimeout.ToString();

            txtDbMinPoolSize.Text = DatabaseSettingManager.Config.PoolSettings.MinPoolSize.ToString();
            txtDbMaxPoolSize.Text = DatabaseSettingManager.Config.PoolSettings.MaxPoolSize.ToString();

            // -------------------------------------------------------------
            // Load the system settings
            // -------------------------------------------------------------
            SystemSettingManager.LoadSystemSetting();

            // Access settings
            Console.WriteLine(SystemSettingManager.Config.Description);
            Console.WriteLine(SystemSettingManager.Config.RestartTime);

            // -------------------------------------------------------------
            // set checkboxes
            // -------------------------------------------------------------
            string restartTime = SystemSettingManager.GetRestartTime();
            bool autoStart = SystemSettingManager.IsAutoStartEnabled();
            bool excludeReceipt = SystemSettingManager.IsExcludeReceiptEnabled();

            bool isGeneralLog = SystemSettingManager.IsLoggingEnabled("General");
            bool isDumpLog = SystemSettingManager.IsLoggingEnabled("Dump");
            bool isReceiptLog = SystemSettingManager.IsLoggingEnabled("Receipt");
            bool isRawLog = SystemSettingManager.IsLoggingEnabled("Raw");
            bool isDecodeLog = SystemSettingManager.IsLoggingEnabled("Decode");
            bool isDecryptLog = SystemSettingManager.IsLoggingEnabled("Decrypt");

            chkDebugLog.Checked = isGeneralLog;
            chkDumpIsoLog.Checked = isDumpLog;
            chkCreateReceipt.Checked = isReceiptLog;
            chkRawLog.Checked = isRawLog;
            chkDecodeLog.Checked = isDecodeLog;
            chkDecryptLog.Checked = isDecryptLog;

            txtRestartTime.Text = restartTime;
            chkAutoStart.Checked = autoStart;
            chkExcludeTransReceipt.Checked = excludeReceipt;

            // -------------------------------------------------------------
            // set refresh matrics
            // -------------------------------------------------------------
            int refreshMatrics = SystemSettingManager.RefreshMetrics();
            int refreshProactive = SystemSettingManager.RefresProactive();

            txtRefreshMatrics.Text = refreshMatrics.ToString();
            txtRefreshProactive.Text = refreshProactive.ToString();

            // -------------------------------------------------------------
            // set timer interval
            // -------------------------------------------------------------
            tmrRefresh.Interval = refreshMatrics;
            tmrProactive.Interval = refreshProactive;
            
            uptimeTimer = new System.Windows.Forms.Timer();
            uptimeTimer.Interval = 1000;
            uptimeTimer.Tick += UptimeTimer_Tick;

            lblStatus.Text = "🔴 Stopped";
            lblStatus.ForeColor = Color.Red;
            lblStats.Text = "Uptime: 00:00:00";

            tmrDateTime.Interval = 1000; // 1 second
            tmrDateTime.Tick += tmrDateTime_Tick;
            tmrDateTime.Start();

            // ------------------------------------------------------
            // ListView - Connected Clients
            // ------------------------------------------------------
            // Configure Client ListView
            lvwClient.View = View.Details;
            lvwClient.FullRowSelect = true;
            lvwClient.GridLines = true;

            lvwClient.Columns.Clear();
            lvwClient.Columns.Add("Client IP", 130, HorizontalAlignment.Left);
            lvwClient.Columns.Add("Port", 80, HorizontalAlignment.Center);
            lvwClient.Columns.Add("Connected At", 180, HorizontalAlignment.Left);
            lvwClient.Columns.Add("Request Message", 200, HorizontalAlignment.Left);
            lvwClient.Columns.Add("Response Message", 200, HorizontalAlignment.Left);

            // 🔑 NEW COLUMN (internal identity)
            lvwClient.Columns.Add("CID", 90, HorizontalAlignment.Left);
            // ------------------------------------------------------
            // ListView - Connected Clients
            // ------------------------------------------------------

            // ------------------------------------------------------
            // ListView - Fields
            // ------------------------------------------------------
            // Configure Parsed Response ListView
            lvwFields.View = View.Details;
            lvwFields.FullRowSelect = true;
            lvwFields.GridLines = true;

            // Clear any existing columns first
            lvwFields.Columns.Clear();

            // Add columns
            lvwFields.Columns.Add("Line#", 60, HorizontalAlignment.Left);
            lvwFields.Columns.Add("Bit", 60, HorizontalAlignment.Left);
            lvwFields.Columns.Add("Size", 80, HorizontalAlignment.Left);
            lvwFields.Columns.Add("Length", 80, HorizontalAlignment.Left);
            lvwFields.Columns.Add("Value", 300, HorizontalAlignment.Left);
            // ------------------------------------------------------
            // ListView - Fields
            // ------------------------------------------------------


            // ------------------------------------------------------
            // ListView - POS Incoming Messages
            // ------------------------------------------------------
            // Configure Client ListView
            lvwIncomingPOSMessages.View = View.Details;
            lvwIncomingPOSMessages.FullRowSelect = true;
            lvwIncomingPOSMessages.GridLines = true;

            lvwIncomingPOSMessages.Columns.Clear();            
            lvwIncomingPOSMessages.Columns.Add("Client IP", 130, HorizontalAlignment.Left);
            lvwIncomingPOSMessages.Columns.Add("Port", 80, HorizontalAlignment.Center);
            lvwIncomingPOSMessages.Columns.Add("Connected At", 180, HorizontalAlignment.Left);
            lvwIncomingPOSMessages.Columns.Add("Request Message", 280, HorizontalAlignment.Left);

            // 🔑 NEW COLUMN (internal identity)
            lvwIncomingPOSMessages.Columns.Add("CID", 100, HorizontalAlignment.Left);
            // ------------------------------------------------------
            // ListView - POS Incoming Messages
            // ------------------------------------------------------

            initResponse();

            BitmapParser parser = new BitmapParser();

            // Application version
            string appName = "HOST BRIDGE LISTENER (PROACTIVE)";
            string publishversion = AppVersionHelper.GetPublishVersion();
            Console.WriteLine($"Published Version: {publishversion}");

            string fileversion = AppVersionHelper.GetFileVersion();
            Console.WriteLine($"Executable File Version: {fileversion}");

            this.Text = $"{appName} | v{publishversion}";

            btnListen.Text = "▶ Start Listening";
            isRunning = false;
            MessagePipeline.IsRunning = false;
            
            await autoRunApps(); // check auto run

        }


        private async void btnListen_Click(object sender, EventArgs e)
        {
            if (!isRunning)
            {
                try
                {
                    int port = int.Parse(txtServerPort.Text);
                    server = new TcpListener(IPAddress.Any, port);
                    server.Start();

                    isRunning = true;
                    MessagePipeline.IsRunning = true;

                    _ = Task.Run(() => AcceptClientsAsync()); // Run server loop in background

                    manager.StartWorkers(this, workerCount);
                    
                    lblStatus.Text = $"🟢 Listening on {txtServerIP.Text}:{port}";
                    lblStatus.ForeColor = Color.Green;

                    string logstring = $"Server started on port {port}";
                    AppendText($"[{Utilities.getCurrentDateTime()}] {logstring}\r\n");

                    Logs.Connection(logstring); // write log

                    startTime = DateTime.Now;
                    uptimeTimer.Start();

                    btnListen.Text = "⏹ Stop Listening";
                    btnListen.BackColor = Color.Red;

                    chkHoldResp_CheckedChanged(sender, e);

                    tmrDateTime.Enabled = true;

                    tmrRefresh.Enabled = true;
                    trmSockets.Enabled = true;
                    tmrProactive.Enabled = true;

                }
                catch (Exception ex)
                {
                    AppendText($"[{Utilities.getCurrentDateTime()}] Error starting server: " + ex.Message + "\r\n");
                }
            }
            else
            {
                StopServer();
                btnListen.BackColor = Color.Green;

                tmrDateTime.Enabled = false;

                tmrRefresh.Enabled = false;
                trmSockets.Enabled = false;
                tmrProactive.Enabled = false;
            }
        }

        private void StopServer()
        {
            try
            {
                isRunning = false;
                MessagePipeline.IsRunning = false;

                server?.Stop();
                server = null;

                lblStatus.Text = "🔴 Stopped";
                lblStatus.ForeColor = Color.Red;
                AppendText($"[{Utilities.getCurrentDateTime()}] Server stopped\r\n");

                uptimeTimer.Stop();
                btnListen.Text = "▶ Start Listening";

                // clear
                lvwClient.Items.Clear();
                lvwFields.Items.Clear();
                rtbLogs.Clear();
            }
            catch (Exception ex)
            {
                AppendText($"[{Utilities.getCurrentDateTime()}] Error stopping server: " + ex.Message + "\r\n");
            }
        }

        private async Task AcceptClientsAsync()
        {
            try
            {
                while (isRunning)
                {
                    var client = await server.AcceptTcpClientAsync();

                    // ✅ Increase socket timeout
                    client.ReceiveTimeout = 60000; // 60 sec
                    client.SendTimeout = 60000;

                    var endPoint = (IPEndPoint)client.Client.RemoteEndPoint;
                    string ip = endPoint.Address.ToString();
                    int port = endPoint.Port;

                    // Generate 8-character correlation ID
                    string correlationId = Guid.NewGuid().ToString("N").Substring(0, 8);

                    // 🚫 Do NOT call AddClient here
                    _ = HandleClientAsync(client, ip, port, correlationId);
                }
            }
            catch (ObjectDisposedException)
            {
                // Server stopped
            }
            catch (Exception ex)
            {
                this.Invoke((MethodInvoker)(() =>
                    AppendText("Error: " + ex.Message + "\r\n")));
            }
        }

        private async Task HandleClientAsync(TcpClient client, string ip, int port, string correlationId)
        {
            string clientEndPoint = $"{ip}:{port}|CID:{correlationId}";
            AppendText($"Client connected: {clientEndPoint}\r\n");
            Logs.Connection($"Client connected: {clientEndPoint}");

            NetworkStream stream = null;
            bool clientRemoved = false;
            int timeoutCount = 0;

            byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);

            IncrementConnections(); // NEW: count this client

            try
            {
                client.Client.SetSocketOption(
                    SocketOptionLevel.Socket,
                    SocketOptionName.KeepAlive,
                    true);

                stream = client.GetStream();
                stream.ReadTimeout = 60000;
                stream.WriteTimeout = 60000;

                while (true)
                {
                    int bytesRead;

                    try
                    {
                        using (CancellationTokenSource cts =
                               new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                        {
                            bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
                        }

                        timeoutCount = 0;
                    }
                    catch (OperationCanceledException)
                    {
                        timeoutCount++;

                        AppendText($"[WARN] {clientEndPoint} timeout #{timeoutCount}\r\n");

                        if (timeoutCount >= 3)
                        {
                            AppendText($"[INFO] {clientEndPoint} disconnected after repeated timeout\r\n");
                            break;
                        }

                        continue;
                    }
                    catch (IOException ioEx) when (
                        (ioEx.InnerException as SocketException)?.SocketErrorCode ==
                        SocketError.ConnectionReset)
                    {
                        AppendText($"[INFO] Client reset: {clientEndPoint}\r\n");
                        break;
                    }
                    catch (Exception ex)
                    {
                        AppendText($"[ERROR] [{clientEndPoint}] {ex.Message}\r\n");
                        break;
                    }

                    if (bytesRead == 0)
                    {
                        AppendText($"[INFO] Client disconnected: {clientEndPoint}\r\n");
                        break;
                    }

                    byte[] raw = new byte[bytesRead];
                    Buffer.BlockCopy(buffer, 0, raw, 0, bytesRead);

                    string iso = BitConverter.ToString(raw).Replace("-", "");

                    // Enqueue message
                    MessagePipeline.Queue.Enqueue(new PosMessage
                    {
                        IP = ip,
                        Port = port,
                        ISOMessage = iso,
                        CorrelationId = correlationId,
                        ReceivedAt = DateTime.Now
                    });

                    IncrementMessagesPerSecond(); // NEW: count messages

                    await ProcessPOSMessageAsync(raw, client, stream, ip, port, correlationId);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);

                try { client.Close(); } catch { }

                if (!clientRemoved)
                {
                    clientRemoved = true;
                    await RemoveClientAsync(ip, port, correlationId);
                }

                DecrementConnections(); // NEW: client disconnected
            }
        }

        private async Task ProcessPOSMessageAsync(
        byte[] raw,
        TcpClient client,
        NetworkStream stream,
        string ip,
        int port,
        string correlationId)
        {
            string clientEndPoint = $"{ip}:{port}";
            string hexDump = BitConverter.ToString(raw).Replace("-", "");
            Iso8583Message iso = new Iso8583Message();
            int lastInsertedId = 0;
            string pMasterKey = "";
            
            try
            {
                //AppendText($"[DEBUG] [{Utilities.getCurrentDateTime()}] Pure Hex Dump ({raw.Length} bytes): [{hexDump}]\r\n");
                //AppendText($"[DEBUG] [{Utilities.getCurrentDateTime()}] Length [{GetRawDataLength(hexDump)}]\r\n");

                if (chkRawLog.Checked)
                    Logs.Raw(hexDump);

                // Detect message type
                string messageType = MessageOffsetConfig.DetectMessageType(hexDump, AppendText);
                AppendText($"[INFO] message type id: {getMessageTypeID(messageType)}\r\n");
                AppendText($"[INFO] message type: {messageType}\r\n");

                var offsets = MessageOffsetConfig.GetMessageOffsetSetting(messageType + "OffsetSetting", AppendText);
                if (offsets == null)
                {
                    AppendText($"[ERROR] Offset setting not found for message type: {messageType}\r\n");
                    return;
                }

                AppendText($"[INFO] Using offsets from {messageType}OffsetSetting.\r\n");

                // =========================
                // ISO8583 PARSE
                // =========================
                try
                {
                    AppendTextParsed($"[INFO] Iso8583Message\r\n");
                    AppendTextParsed($"[DEBUG] Raw Data: [{hexDump}]");

                    iso.Parse(hexDump);
                    AppendText("--------------------------------------------\r\n");
                    AppendText($"[DEBUG] TPDU : {iso.TPDU}\r\n");
                    AppendText($"[DEBUG] MTI  : {iso.MTI}\r\n");
                    AppendText($"[DEBUG] BMP1 : {iso.BitmapPrimary}\r\n");
                    AppendText($"[DEBUG] BMP2 : {iso.BitmapSecondary ?? "(none)"}\r\n");
                    AppendText("--------------------------------------------\r\n");

                    if (chkDumpIsoLog.Checked)
                        DumpIsoMessage(iso);
                    
                    if (chkDecodeLog.Checked)
                        Logs.Decode($"TPDU: {iso.TPDU}, MTI: {iso.MTI}, Bitmap Primary: {iso.BitmapPrimary}, Bitmap Secondary: {iso.BitmapSecondary}");

                }
                catch (Exception parseEx)
                {
                    AppendText($"[ERROR] ISO8583 parse failed: {parseEx.Message}\r\n");
                    return; // do NOT continue on bad frame
                }

                // =========================
                // BYPASS CHECK
                // =========================
                if (!IsBypassMessage(iso.TPDU, iso.MTI, iso.BitmapPrimary))
                {
                    AppendText("[INFO] Message bypassed\r\n");

                    if (!chkHoldResp.Checked)
                    {
                        // send response
                        await SendResponseAsync(stream, clientEndPoint, hexDump, messageType, ip, port, correlationId);
                    }
                    else
                    {
                        AppendText("[INFO] RESPONSE ON-HOLD\r\n");
                        await AddMessageRowAsync(ip, port, hexDump, "RESPONSE ON-HOLD", correlationId);
                    }
                    
                    return;
                }

                // =========================
                // FIELD EXTRACTION
                // =========================
                if (!chkHoldResp.Checked)
                {
                    string searchKey = Utilities.FindSearchKey(hexDump, Utilities.searchKeyMap);

                    if (searchKey == null)
                    {
                        AppendText("[ERROR] No valid search key found in raw data.\r\n");

                        // send response
                        await SendResponseAsync(stream, clientEndPoint, hexDump, messageType, ip, port, correlationId);

                        return; // exit early
                    }

                    EncryptedBlockResult result = null;

                    if (!string.IsNullOrEmpty(searchKey))
                    {
                        result = EncryptedBlockHelper.GetEncryptedBlock(hexDump, searchKey, searchHeaderKey, AppendText);
                    }

                    if (result == null)
                    {
                        AppendText($"[ERROR] Failed to extract EncryptedBlock for keys: {string.Join(", ", Utilities.searchKeyMap)}\r\n");

                        // send response
                        await SendResponseAsync(stream, clientEndPoint, hexDump, messageType, ip, port, correlationId);

                        return; // exit early to avoid null reference
                    }

                    string pPAN = result.PAN;
                    string pExpiryDate = result.Expiry;
                    string pTID = searchKey;
                    string pEncryptedBlock = result.EncryptedBlock;

                    pMasterKey = Utilities.getMasterKey(pPAN, pExpiryDate, pTID);

                    AppendText(
                        $"[RESULT:ExtractFields]-----------------------------\r\n" +
                        $"[RESULT] PAN: [{pPAN}]\r\n" +
                        $"[RESULT] ExpiryDate: [{pExpiryDate}]\r\n" +
                        $"[RESULT] TID: [{pTID}]\r\n" +
                        $"[RESULT] EncryptedBlock Length: [{pEncryptedBlock.Length}]\r\n" +
                        $"[RESULT] EncryptedBlock: [{pEncryptedBlock}]\r\n" +
                        $"[RESULT] MasterKey Length: [{pMasterKey.Length}]\r\n" +
                        $"[RESULT] MasterKey: [{pMasterKey}]\r\n" +
                        $"[RESULT:ExtractFields]-----------------------------\r\n"
                    );

                    // Get ip/port
                    var clientTuple = Utilities.ParseClientConnection(clientEndPoint);

                    string rawDataHash = Utilities.ComputeMD5(hexDump);
                    AppendText($"[DEBUG] Raw Data Hash: {rawDataHash}\r\n");

                    POSMessages posMsg = new POSMessages
                    {
                        MessageDate = Utilities.getCurrentDate(),
                        MessageTime = Utilities.getCurrentTime(),
                        TerminalID = pTID,
                        ClientIP = clientTuple.ClientIP,
                        ClientPort = clientTuple.ClientPort,
                        RawDataLength = hexDump.Length,
                        RawData = hexDump,
                        EncryptedBlockLength = pEncryptedBlock?.Length ?? 0,
                        EncryptedBlock = pEncryptedBlock,
                        DataHash = rawDataHash,
                        ReceivedAt = Utilities.getCurrentDateTime(),
                        Notes = "Received from POS"
                    };

                    // Save incoming messages from POS
                    AppendText("++++++++++++++++++++ PROCESSED POS MESSAGES ++++++++++++++++++++\r\n");
                    AppendText("[POS INFO] Saving incoming POS message...\r\n");
                    
                    lastInsertedId = 0;

                    for (int attempt = 1; attempt <= retryCount; attempt++)
                    {
                        try
                        {
                            lastInsertedId = await SavePOSMessagesAsync(posMsg).ConfigureAwait(false);
                            await Task.Delay(200); // add delay

                            AppendText($"[POS INFO] POS Message Last Inserted ID(lastInsertedId): {lastInsertedId}\r\n");

                            if (lastInsertedId > 0)
                                AppendText("[DATABASE INFO] Success to save POS message.\r\n");
                            else
                                AppendText("[DATABASE INFO] Failed to save POS message.\r\n");

                            break; // success, exit retry loop
                        }
                        catch (MySqlException ex) when (ex.Number == deadlock_) // deadlock
                        {
                            AppendText($"[POS WARNING] Deadlock detected on insert. Retrying attempt {attempt}...\r\n");

                            if (attempt == retryCount)
                            {
                                AppendText("[POS ERROR] Deadlock retry limit reached. Failed to save POS message.\r\n");
                                AppendText($"{ex.Message}\r\n{ex.StackTrace}\r\n");
                                throw; // propagate after max retries
                            }

                            var rnd = new Random();
                            await Task.Delay(200 * attempt + rnd.Next(50, 150));
                        }
                        catch (Exception ex)
                        {
                            AppendText("[POS ERROR] Failed to save POS message.\r\n");
                            AppendText($"{ex.Message}\r\n{ex.StackTrace}\r\n");
                            throw; // propagate other exceptions
                        }
                    }

                    AppendText("++++++++++++++++++++ PROCESSED POS MESSAGES ++++++++++++++++++++\r\n");

                    // =========================
                    // DECRYPT (ONLY IF COMPLETE)
                    // =========================
                    if (!string.IsNullOrEmpty(pEncryptedBlock))
                    {
                        try
                        {
                            bool isExcludeTransReceipt = false;

                            if (chkExcludeTransReceipt.Checked)
                            {
                                if (!pTID.Equals("11111111") && !pTID.Equals("22222222"))
                                {
                                    isExcludeTransReceipt = true;
                                }
                            }

                            if (!isExcludeTransReceipt)
                            {
                                //AppendText("[DEBUG] Calling createReceipt() ...\r\n");

                                /*
                                AppendText(
                                    $"[createReceipt]-----------------------------\r\n" +
                                    $"Raw Length: [{hexDump.Length}]\r\n" +
                                    $"Raw: [{hexDump}]\r\n" +
                                    $"PAN: [{pPAN}]\r\n" +
                                    $"ExpiryDate: [{pExpiryDate}]\r\n" +
                                    $"TID: [{pTID}]\r\n" +
                                    $"EncryptedBlock Length: [{pEncryptedBlock.Length}]\r\n" +
                                    $"EncryptedBlock: [{pEncryptedBlock}]\r\n" +
                                    $"MasterKey Length: [{pMasterKey.Length}]\r\n" +
                                    $"MasterKey: [{pMasterKey}]\r\n" +
                                    $"createReceipt]-----------------------------\r\n"
                                );
                                */

                                AppendText("[RECEIPT] Creating POS receipt...\r\n");
                                await createReceiptAsync(pEncryptedBlock, pMasterKey, clientEndPoint, messageType, posMsg, mLastInsert, lastInsertedId).ConfigureAwait(false);

                                AppendText("[DEBUG] createReceipt() executed successfully.\r\n");

                            }

                            if (chkDecryptLog.Checked)
                                Logs.Decrypt($"PAN: {pPAN}, ExpiryDate: {pExpiryDate}, TID: {pTID}, Length: {pEncryptedBlock.Length}, MasterKey: {pMasterKey}");
                        }
                        catch (Exception decEx)
                        {
                            AppendText($"[ERROR] createReceipt() failed: {decEx.Message}\r\n");
                        }
                    }

                    // send response
                    await SendResponseAsync(stream, clientEndPoint, hexDump, messageType, ip, port, correlationId);
                    
                }
                else
                {
                    AppendText("[INFO] RESPONSE ON-HOLD\r\n");

                    await AddMessageRowAsync(ip, port, hexDump, "RESPONSE ON-HOLD", correlationId);
                }
                
            }
            catch (Exception ex)
            {
                AppendText($"[ERROR] ProcessPOSMessageAsync failed for {clientEndPoint}: {ex.Message}\r\n");
            }
        }
        
        private async Task SafeWriteAsync(NetworkStream stream, byte[] data)
        {
            try
            {
                if (stream != null && stream.CanWrite)
                {
                    await stream.WriteAsync(data, 0, data.Length);
                }
            }
            catch (ObjectDisposedException)
            {
                AppendText("[INFO] Stream already closed while sending response.\r\n");
            }
            catch (IOException ioEx)
            {
                AppendText($"[WARN] Network write failed: {ioEx.Message}\r\n");
            }
            catch (Exception ex)
            {
                AppendText($"[ERROR] Unexpected write error: {ex.Message}\r\n");
            }
        }

        private byte[] BuildResponse(string messageType)
        {
            byte[] tpdu = new byte[] { 0x60, 0x01, 0x24, 0x08, 0x03 };
            byte[] mti = new byte[] { 0x02, 0x11 };

            var fields = new Dictionary<int, string>
            {
                { 39, txtServRespDE39.Text },  // Response code
                { 46, txtServRespDE46.Text }   // Additional data or invoice info
            };

            byte[] response = PosMessageBuilder.GetResponse(tpdu, mti, fields);
            string hexMessage = BitConverter.ToString(response).Replace("-", "");

            Console.WriteLine($"Response HEX: {hexMessage}");
            Console.WriteLine($"Length (bytes): {response.Length}");

            return response;
        }


        // Add row with full columns
        // Thread-safe method to add a client/message row
        private async Task<int> AddMessageRowAsync(string ip, int port, string request, string response, string correlationId)
        {
            int rowIndex = -1;

            try
            {
                //AppendText("++++++++++++++++++++ REQUEST/RESPONSE ISO MESSAGE ++++++++++++++++++++\r\n");
                //AppendText($"[{Utilities.getCurrentDateTime()}] [IP]:[{ip}] | PORT:[{port}] | CORRELATION ID:[{correlationId}]\r\n");
                //AppendText($"[{Utilities.getCurrentDateTime()}] [REQUEST ISO] ->Length:[{request.Length}] | [{request}]\r\n");
                //AppendText($"[{Utilities.getCurrentDateTime()}] [RESPONSE ISO]->Length:[{response.Length}] | [{response}]\r\n");
                //AppendText("++++++++++++++++++++ REQUEST/RESPONSE ISO MESSAGE ++++++++++++++++++++\r\n");

                void AddRow()
                {
                    // Check if the client already exists (avoid duplicates)
                    var existingItem = lvwClient.Items
                        .Cast<ListViewItem>()
                        .FirstOrDefault(i => i.Tag != null && i.Tag.ToString() == correlationId);

                    if (existingItem != null)
                    {
                        // Update existing row
                        existingItem.SubItems[2].Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); // Timestamp
                        existingItem.SubItems[3].Text = request;
                        existingItem.SubItems[4].Text = response;
                        rowIndex = existingItem.Index;
                        lvwClient.EnsureVisible(rowIndex);
                        return;
                    }

                    // Add new row
                    var item = new ListViewItem(ip);
                    item.SubItems.Add(port.ToString());
                    item.SubItems.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    item.SubItems.Add(request);
                    item.SubItems.Add(response);
                    item.SubItems.Add(correlationId);
                    item.Tag = correlationId;

                    rowIndex = lvwClient.Items.Add(item).Index;
                    lvwClient.EnsureVisible(rowIndex);

                    // Increment client count
                    clientCount++;
                }

                if (lvwClient.InvokeRequired)
                    lvwClient.BeginInvoke(new Action(AddRow));
                else
                    AddRow();

                await Task.Delay(DELAY_TIMEOUT); // Optional
            }
            catch (Exception ex)
            {
                AppendText($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [ERROR] Error adding message row: {ex.Message}\r\n");
            }

            return rowIndex;
        }

        // Thread-safe method to remove a client row
        private void RemoveClientFromListView(string ip, int port, string correlationId)
        {
            try
            {
                void RemoveRow()
                {
                    string clientEndPoint = $"{ip}:{port}";
                    string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                    // Find the item by correlationId
                    var itemToRemove = lvwClient.Items
                        .Cast<ListViewItem>()
                        .FirstOrDefault(i => i.Tag != null && i.Tag.ToString() == correlationId &&
                                             i.Text == ip && i.SubItems.Count > 1 && i.SubItems[1].Text == port.ToString());

                    if (itemToRemove != null)
                    {
                        lvwClient.Items.Remove(itemToRemove);
                        clientCount = Math.Max(0, clientCount - 1);
                        AppendText($"[{time}] [INFO] Removed client {clientEndPoint} (CorrelationId: {correlationId})\r\n");
                    }
                    else
                    {
                        AppendText($"[{time}] [WARN] Client {clientEndPoint} (CorrelationId: {correlationId}) not found in ListView\r\n");
                    }
                }

                if (lvwClient.InvokeRequired)
                    lvwClient.BeginInvoke(new Action(RemoveRow));
                else
                    RemoveRow();
            }
            catch (Exception ex)
            {
                AppendText($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [ERROR] Error removing client: {ex.Message}\r\n");
            }
        }

        private void UptimeTimer_Tick(object sender, EventArgs e)
        {
            TimeSpan uptime = DateTime.Now - startTime;
            lblStats.Text = $"Uptime: {uptime:hh\\:mm\\:ss}";
        }

        private async Task RemoveClientAsync(string ip, int port, string correlationId)
        {
            string clientEndPoint = $"{ip}:{port}";
            string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            try
            {
                AppendText($"[{time}] [INFO] RemoveClientAsync triggered for {clientEndPoint} (CorrelationId: {correlationId})\r\n");

                if (lvwClient.InvokeRequired)
                {
                    // Use BeginInvoke for non-blocking UI update
                    lvwClient.BeginInvoke(new Action(() =>
                        RemoveClientFromListView(ip, port, correlationId)
                    ));
                }
                else
                {
                    RemoveClientFromListView(ip, port, correlationId);
                }

                // Keep method async-friendly
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                AppendText($"[{DateTime.Now}] [ERROR] RemoveClientAsync error for {clientEndPoint} (CorrelationId: {correlationId}): {ex.Message}\r\n");
            }
        }

        private void AppendText(string text)
        {
            if (IsDisposed) return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendTextInternal), text);
            }
            else
            {
                AppendTextInternal(text);
            }
        }

        private void AppendTextInternal(string text)
        {
            rtbLogs.AppendText(text);
            Logs.General(text);
        }


        private void AppendTextParsed(string text)
        {
            // Prepend timestamp and ensure newline
            //string timestampedText = $"[{DateTime.Now:HH:mm:ss}] {text}{Environment.NewLine}";
            string timestampedText = $"{text}";

            if (rtbParsed.InvokeRequired)
            {
                rtbParsed.Invoke(new Action(() => rtbParsed.AppendText(timestampedText)));
            }
            else
            {
                rtbParsed.AppendText(timestampedText);
            }
            
        }
        
        private void AppendParseResponse(string text)
        {
            if (InvokeRequired)
            {
                this.Invoke(new Action<string>(AppendText), text);
            }
            else
            {
                rtbParseResponse.Clear();
                rtbParseResponse.AppendText(text);
            }
        }

        private void btnClearLogs_Click(object sender, EventArgs e)
        {
            rtbLogs.Clear();
        }

        private void btnClearClient_Click(object sender, EventArgs e)
        {
            lvwClient.Items.Clear();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            lvwClient.Items.Clear();
            rtbLogs.Clear();
            rtbParseResponse.Clear();
        }

        private void ParseIsoResponse(string json, ListView lvFields)
        {
            try
            {
                JObject obj = JObject.Parse(json);

                var parsed = obj["parsed"];
                if (parsed == null) return;

                // Ensure UI updates happen on the UI thread
                if (InvokeRequired)
                {
                    this.Invoke(new Action(() => ParseIsoResponse(json, lvFields)));
                    return;
                }

                // --- Fill textboxes ---
                txtRespLenChar.Text = parsed["LENGTH(CHAR)"]?.ToString();
                txtRespLenByte.Text = parsed["LENGTH(BYTES)"]?.ToString();
                txtRespTPDU.Text = parsed["TPDU"]?.ToString();
                txtRespMsgType.Text = parsed["MESSAGE TYPE"]?.ToString();
                txtRespBitmap.Text = parsed["BITMAP"]?.ToString();

                // --- Prepare ListView ---
                lvFields.Items.Clear();
                int lineNum = 1;

                var fields = parsed["FIELDS"] as JObject;
                if (fields != null)
                {
                    foreach (var field in fields.Properties())
                    {
                        var f = field.Value;
                        string bit = f["bit"]?.ToString();
                        string size = f["size"]?.ToString();
                        string length = f["length"]?.ToString();
                        string value = f["value"]?.ToString();

                        ListViewItem item = new ListViewItem(lineNum.ToString());
                        item.SubItems.Add(bit);
                        item.SubItems.Add(size);
                        item.SubItems.Add(length);
                        item.SubItems.Add(value);

                        lvFields.Items.Add(item);
                        lineNum++;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Exception error message {ex.Message}");
                MessageBox.Show("Error parsing response: " + ex.Message);
            }
        }

        /*
        private byte[] HexStringToBytes(string hex)
        {
            AppendText($"[INFO] --- HexStringToBytes ---\r\n");
            AppendText($"[INFO] --- hex=[{hex}] ---\r\n");
            AppendText($"[INFO] --- length=[{hex.Length}] ---\r\n");

            if (hex.Length % 2 != 0)
            {
                AppendText($"[ERROR] Invalid hex length. Value=[{hex}]\r\n");
                throw new ArgumentException("Invalid hex length");
            }

            AppendText($"[INFO] Valid hex length. Value=[{hex}]\r\n");

            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < hex.Length; i += 2)
                bytes[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);

            AppendText("[INFO] Hex conversion successful\r\n");

            return bytes;
        }
        */
        private byte[] HexStringToBytes(string hex)
        {
            AppendText($"[INFO] --- HexStringToBytes ---\r\n");
            AppendText($"[INFO] Raw hex=[{hex}] ---\r\n");
            AppendText($"[INFO] Raw hex length = {hex?.Length ?? 0}\r\n");

            if (string.IsNullOrWhiteSpace(hex))
            {
                AppendText("[ERROR] Hex string is null or empty\r\n");
                throw new ArgumentException("Hex string is empty");
            }

            // Clean the string: remove spaces, tabs, CR/LF
            hex = hex.Replace(" ", "")
                     .Replace("\t", "")
                     .Replace("\r", "")
                     .Replace("\n", "")
                     .Trim();

            AppendText($"[INFO] Cleaned hex length = {hex.Length}\r\n");

            // Validate even length
            if (hex.Length % 2 != 0)
            {
                AppendText($"[ERROR] Invalid hex length after cleaning. Value=[{hex}]\r\n");
                throw new ArgumentException("Invalid hex length");
            }

            byte[] bytes = new byte[hex.Length / 2];

            for (int i = 0; i < hex.Length; i += 2)
            {
                string pair = hex.Substring(i, 2);
                try
                {
                    bytes[i / 2] = Convert.ToByte(pair, 16);
                }
                catch (Exception)
                {
                    AppendText($"[ERROR] Invalid hex character at position {i}-{i + 1}: '{pair}'\r\n");
                    throw new ArgumentException($"Invalid hex character at position {i}-{i + 1}: '{pair}'");
                }
            }

            //AppendText($"[INFO] Hex conversion successful. Total bytes = {bytes.Length}\r\n");
            //AppendText($"[DEBUG] First 16 bytes = {BitConverter.ToString(bytes.Take(16).ToArray())}\r\n"); // optional preview

            return bytes;
        }

        private byte[] HexStringToBytesFast(string hex)
        {
            //AppendText($"[INFO] --- HexStringToBytesFast ---\r\n");
            //AppendText($"[INFO] Raw hex=[{hex}] ---\r\n");
            //AppendText($"[INFO] Raw hex length = {hex?.Length ?? 0}\r\n");

            if (string.IsNullOrWhiteSpace(hex))
            {
                AppendText("[ERROR] Hex string is null or empty\r\n");
                throw new ArgumentException("Hex string is empty");
            }

            // Clean the string: remove all non-hex characters (spaces, CR/LF, tabs, etc.)
            hex = Regex.Replace(hex, @"[^0-9A-Fa-f]", "");

            //AppendText($"[INFO] Cleaned hex length = {hex.Length}\r\n");

            if (hex.Length % 2 != 0)
            {
                AppendText($"[ERROR] Invalid hex length after cleaning. Value=[{hex}]\r\n");
                throw new ArgumentException("Invalid hex length");
            }

            // Convert using Linq: every 2 chars → byte
            byte[] bytes = Enumerable.Range(0, hex.Length / 2)
                                     .Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16))
                                     .ToArray();

            //AppendText($"[INFO] Hex conversion successful. Total bytes = {bytes.Length}\r\n");
            //AppendText($"[DEBUG] First 16 bytes = {BitConverter.ToString(bytes.Take(16).ToArray())}\r\n");

            return bytes;
        }

        private void btnDecryptHardcoded_Click(object sender, EventArgs e)
        {
            try
            {
                AppendText("[DEBUG] --- Hardcoded Decryption Started ---\r\n");

                // 0️⃣ Encrypted HEX and Key
                //string hexEncrypted = "258D3CFE53F80DF5D9E36BB0DE2BBD70AA7DF2D7370573050AA1BF3575131CA7C95FE90DE644651F0CA5E5DF2D0BBDE7CB5C2ED1BFB1742E6F7068F8BEFECB79CCE7AF59F9C2638871B820F9760FBA737691C4C5281720A1D1C913943D0C8618B372ABACB89D5A15AEC4B20FB4EF736F13B2502B402CBED2ABB451FE8363950BE62437C7D0E8330FE2380A515B188E49DA1F7F7B9A5F52F13EC547C207F3BE7CC33EC09C958E9C6EEB64EFC71BDC35ADBD22812052F2A3F66FE10F0624BD1DF6C85D832D200D9C0E489CF6A0F1C8C43D9B79C8EEEE154105A7F0593F80B1AA6662004114B7DA1DBE831CFE0DF919D7C2A7D35F414DC5F0A17DD7AFCC8F8224E47E4AF2DDF45AB8DF686ED7026E3FE01A881F21A7216C1FF4C7EB276D436E351E3C264FF7ACF4E727C6B0264536034FB8C25AB971DA6750C2B4E9999CA1CCA84125F8CBDA22272AE0BC24EEE235AE38CB73FD";
                //string PAN = DecryptConfig.GetReportSetting("PAN");
                //string ExpiryDate = DecryptConfig.GetReportSetting("ExpiryDate");
                //string TID = DecryptConfig.GetReportSetting("TID");
                //string MasterKey = DecryptConfig.GetReportSetting("Key");

                string hexEncrypted = "1C7E738C58D8B7490A72C032B69913646589B2345A52899B001D4FC8FBCD802071F894F3EE9DCB8ECFBE01535E08ADAF293679300782D27706070B9E560A550EF7287B0B37F4AF016EB1F46A41D72EEBF876BE1153E75D5A22DD38D1405B686B8E51C246CCB96A38D3129B1600A9DA5DB1312F51AD801046DE5D0E7C3C27464C1004298CAD21A213DF331EAA1C41C49163F3E2F76150E26A060D9E2D78BCFC750B78DF28A995CF64C660A6F8883ACFBB4E99E87F1970D3752EEA3E194BC8509BA182D209631F435CA5F4CB86F48895F992794DAE8A92851FC13EE6EE968E875BC344790B59845DF1257AD09E9D061812C8A679C767274E1526C26A12BD4DB75E275CCCA4D55B60A3699CEB192AA29CD04D09F4952F97CA0AF70382E8460ED3A9A33C51022FD705525C85650E698F062C9116C49C06A5FAABFCB8CB9A6F790F96C1486B5B16B4763980096B5D86C58161DB918763812D270D73E6296EB07BA5CD64A79E5AB20708653013329ED1DDBC70489DB4C804526A47D023CDFA54291DD3DEF8B3009CF7DA8B5A33C3E775F02075DC08CF602FEE06BFF4CB4047681C589EFE8104FFCC4FD162115F659CC3A17A544CE096D5A3335FE388E6F9565E74B0030000";
                string PAN = "1302";
                string ExpiryDate = "2906";
                string TID = "50008145";
                string MasterKey = "31333032323930363530303038313435";


                AppendText($"[DEBUG] Encrypted length: {hexEncrypted.Length}\r\n");
                AppendText($"[DEBUG] Encrypted: {hexEncrypted}\r\n");
                AppendText($"[DEBUG] Key PAN: {PAN}\r\n");
                AppendText($"[DEBUG] Key ExpiryDate: {ExpiryDate}\r\n");
                AppendText($"[DEBUG] Key TID: {TID}\r\n");
                AppendText($"[DEBUG] Key HEX: {MasterKey}\r\n");

                if (string.IsNullOrEmpty(MasterKey))
                {
                    AppendText("[ERROR] Key not found in configuration. Check your appsettings.json file.\r\n");
                    return;
                }

                // 1️⃣ Convert HEX to bytes
                byte[] key = HexStringToBytes(MasterKey);
                byte[] encryptedBytes = HexStringToBytes(hexEncrypted);
                AppendText($"[DEBUG] Converted HEX to byte arrays.\r\n");
                AppendText($"[DEBUG] Encrypted bytes length: {encryptedBytes.Length}\r\n");

                // 2️⃣ 3DES ECB decryption
                AppendText("[DEBUG] Starting 3DES decryption (ECB, NoPadding)...\r\n");
                byte[] decryptedBytes;
                using (TripleDESCryptoServiceProvider tdes = new TripleDESCryptoServiceProvider())
                {
                    tdes.Key = key;
                    tdes.Mode = CipherMode.ECB;
                    tdes.Padding = PaddingMode.None;

                    using (ICryptoTransform decryptor = tdes.CreateDecryptor())
                    {
                        decryptedBytes = decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);
                    }
                }
                AppendText("[DEBUG] 3DES decryption complete.\r\n");
                AppendText($"[DEBUG] Decrypted bytes length: {decryptedBytes.Length}\r\n");
                AppendText($"[DEBUG] First 16 bytes: {BitConverter.ToString(decryptedBytes.Take(16).ToArray())}\r\n");
                AppendText($"[DEBUG] Last 16 bytes: {BitConverter.ToString(decryptedBytes.Skip(decryptedBytes.Length - 16).ToArray())}\r\n");

                byte[] finalBytes = decryptedBytes;

                // 2️⃣a Trim repeating 8-byte ECB padding blocks
                int trimIndex = finalBytes.Length;
                if (trimIndex >= 8)
                {
                    byte[] lastBlock = finalBytes.Skip(trimIndex - 8).Take(8).ToArray();
                    while (trimIndex >= 8 && finalBytes.Skip(trimIndex - 8).Take(8).SequenceEqual(lastBlock))
                    {
                        trimIndex -= 8;
                    }
                    if (trimIndex != finalBytes.Length)
                    {
                        finalBytes = finalBytes.Take(trimIndex).ToArray();
                        AppendText($"[DEBUG] Trimmed repeating ECB padding. New length: {finalBytes.Length}\r\n");
                    }
                }

                // 3️⃣ Check for GZIP
                if (finalBytes.Length >= 3 && finalBytes[0] == 0x1F && finalBytes[1] == 0x8B && finalBytes[2] == 0x08)
                {
                    AppendText("[DEBUG] GZIP header detected. Attempting decompression...\r\n");
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(finalBytes))
                        using (GZipStream gzip = new GZipStream(ms, CompressionMode.Decompress))
                        using (MemoryStream outMs = new MemoryStream())
                        {
                            gzip.CopyTo(outMs);
                            finalBytes = outMs.ToArray();
                        }
                        AppendText($"[DEBUG] GZIP decompression complete. Decompressed size: {finalBytes.Length} bytes\r\n");
                    }
                    catch (Exception ex)
                    {
                        AppendText($"[ERROR] GZIP decompression failed: {ex.Message}. Using raw decrypted bytes.\r\n");
                    }
                }
                else
                {
                    AppendText("[DEBUG] No GZIP compression detected.\r\n");
                }

                // 4️⃣ Detect file type
                string fileName;
                bool isText = true;
                if (finalBytes.Length >= 4)
                {
                    if (finalBytes[0] == 0xFF && finalBytes[1] == 0xD8) { fileName = "output.jpg"; isText = false; }
                    else if (finalBytes[0] == 0x89 && finalBytes[1] == 0x50) { fileName = "output.png"; isText = false; }
                    else { fileName = $"output.txt"; isText = true; }
                }
                else
                {
                    fileName = "output.bin";
                    isText = false;
                }
                AppendText($"[DEBUG] Output file: {fileName}, IsText: {isText}\r\n");

                // 5️⃣ Trim trailing nulls for text
                if (isText)
                {
                    int length = finalBytes.Length;
                    while (length > 0 && finalBytes[length - 1] == 0x00) length--;
                    finalBytes = finalBytes.Take(length).ToArray();
                    AppendText($"[DEBUG] Trimmed trailing nulls. Final length: {finalBytes.Length}\r\n");
                }

                // 6️⃣ Save output
                File.WriteAllBytes(fileName, finalBytes);
                AppendText($"[DEBUG] Output file saved: {fileName} ({finalBytes.Length} bytes)\r\n");

                MessageBox.Show("Output file is created.");
            }
            catch (Exception ex)
            {
                AppendText($"[ERROR] Decryption failed: {ex.Message}\r\n");
                MessageBox.Show($"Error during decryption: {ex.Message}");
            }
        }
        
        private async Task createReceiptAsync(
        string pEncryptedBlock,
        string pMasterKey,
        string pClientEndPoint,
        string pMessageType,
        POSMessages mPOSMessages,
        LastInserted mLastInserted,
        int lastInsertedId)
        {
            int parsedLastInsertedId = 0;
            
            try
            {
                AppendText("[DEBUG] --- createReceipt Started ---\r\n");

                AppendText($"[DEBUG] Last Inserted ID #1: {mLastInserted.LastInsertedID}\r\n");                
                AppendText($"[DEBUG] Last Inserted ID #3: {lastInsertedId}\r\n");

                // 0️⃣ Encrypted HEX and Key
                string hexEncrypted = pEncryptedBlock;
                string MasterKey = pMasterKey;
                
                //AppendText($"[DEBUG] Master Key HEX-> Len[{MasterKey.Length}] | Value[{MasterKey}]\r\n");
                //AppendText($"[DEBUG] Encrypted Block HEX-> Len:[{hexEncrypted.Length}] | Value:[{hexEncrypted}]\r\n");

                if (string.IsNullOrEmpty(MasterKey))
                {
                    AppendText("[ERROR] Key not found in configuration. Check your appsettings.json file.\r\n");
                    return;
                }

                // 1️⃣ Convert HEX to bytes
                byte[] key = HexStringToBytesFast(MasterKey);
                //AppendText($"[DEBUG]Master key length = {key.Length}\r\n");
                //AppendText($"[DEBUG]Master key bytes  = {BitConverter.ToString(key)}\r\n");

                byte[] encryptedBytes = HexStringToBytesFast(hexEncrypted);
                //AppendText($"[DEBUG]Encrypted block length = {encryptedBytes.Length}\r\n");
                //AppendText($"[DEBUG]Encrypted block bytes  = {BitConverter.ToString(encryptedBytes)}\r\n");
                
                // 1️⃣a Ensure encryptedBytes length is multiple of 8 for 3DES ECB
                int remainder = encryptedBytes.Length % 8;
                if (remainder != 0)
                {
                    int newLen = encryptedBytes.Length + (8 - remainder);
                    Array.Resize(ref encryptedBytes, newLen); // pads with 0x00
                    AppendText($"[DEBUG] Padded encrypted bytes to {newLen} (multiple of 8)\r\n");
                }

                // 2️⃣ 3DES ECB decryption
                AppendText("[DEBUG] Starting 3DES decryption (ECB, NoPadding)...\r\n");
                byte[] decryptedBytes;
                using (TripleDESCryptoServiceProvider tdes = new TripleDESCryptoServiceProvider())
                {
                    tdes.Key = key;
                    tdes.Mode = CipherMode.ECB;
                    tdes.Padding = PaddingMode.None;

                    using (ICryptoTransform decryptor = tdes.CreateDecryptor())
                    {
                        decryptedBytes = decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);
                    }
                }
                AppendText("[DEBUG] 3DES decryption complete.\r\n");
                //AppendText($"[DEBUG] Decrypted bytes length: {decryptedBytes.Length}\r\n");

                byte[] finalBytes = decryptedBytes;

                // 2️⃣a Trim repeating 8-byte ECB padding blocks
                int trimIndex = finalBytes.Length;
                if (trimIndex >= 8)
                {
                    byte[] lastBlock = finalBytes.Skip(trimIndex - 8).Take(8).ToArray();
                    while (trimIndex >= 8 && finalBytes.Skip(trimIndex - 8).Take(8).SequenceEqual(lastBlock))
                    {
                        trimIndex -= 8;
                    }
                    if (trimIndex != finalBytes.Length)
                    {
                        finalBytes = finalBytes.Take(trimIndex).ToArray();
                        AppendText($"[DEBUG] Trimmed repeating ECB padding. New length: {finalBytes.Length}\r\n");
                    }
                }

                // 3️⃣ Check for GZIP compression
                if (finalBytes.Length >= 3 && finalBytes[0] == 0x1F && finalBytes[1] == 0x8B && finalBytes[2] == 0x08)
                {
                    AppendText("[DEBUG] GZIP header detected. Attempting decompression...\r\n");
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(finalBytes))
                        using (GZipStream gzip = new GZipStream(ms, CompressionMode.Decompress))
                        using (MemoryStream outMs = new MemoryStream())
                        {
                            gzip.CopyTo(outMs);
                            finalBytes = outMs.ToArray();
                        }
                        AppendText($"[DEBUG] GZIP decompression complete. Decompressed size: {finalBytes.Length} bytes\r\n");
                    }
                    catch (Exception ex)
                    {
                        AppendText($"[ERROR] GZIP decompression failed: {ex.Message}. Using raw decrypted bytes.\r\n");
                    }
                }
                else
                {
                    AppendText("[DEBUG] No GZIP compression detected.\r\n");
                }

                // 4️⃣ Detect file type and save in LOGS folder
                string timestamp = DateTime.Now.ToString("yyyyMMdd");
                string safeClientEndPoint = pClientEndPoint.Replace(":", "_").Replace(".", "_");
                string outputDir = @"C:\CASTLESTECH_HBL\RECEIPTS";

                // Ensure directory exists
                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                string baseFileName = $"{pMessageType}_{safeClientEndPoint}_{timestamp}_";
                string fullFilePath;
                bool isText = true;

                if (finalBytes.Length >= 4)
                {
                    if (finalBytes[0] == 0xFF && finalBytes[1] == 0xD8)
                    {
                        fullFilePath = Path.Combine(outputDir, $"{baseFileName}.jpg");
                        isText = false;
                    }
                    else if (finalBytes[0] == 0x89 && finalBytes[1] == 0x50)
                    {
                        fullFilePath = Path.Combine(outputDir, $"{baseFileName}.png");
                        isText = false;
                    }
                    else
                    {
                        fullFilePath = Path.Combine(outputDir, $"{baseFileName}.txt");
                        isText = true;
                    }
                }
                else
                {
                    fullFilePath = Path.Combine(outputDir, $"{baseFileName}.bin");
                    isText = false;
                }

                AppendText($"[DEBUG] Output file: {fullFilePath}, IsText: {isText}\r\n");

                // 5️⃣ Trim trailing nulls for text
                if (isText)
                {
                    int length = finalBytes.Length;
                    while (length > 0 && finalBytes[length - 1] == 0x00) length--;
                    finalBytes = finalBytes.Take(length).ToArray();
                    AppendText($"[DEBUG] Trimmed trailing nulls. Final length: {finalBytes.Length}\r\n");
                }

                // 6️⃣ Save output file
                if (chkCreateReceipt.Checked)
                {
                    await Task.Run(() => File.WriteAllBytes(fullFilePath, finalBytes));
                    AppendText($"[DEBUG] Output file saved: {fullFilePath} ({finalBytes.Length} bytes)\r\n");
                }

                // 7️⃣ Clean and convert output file
                string jsonResult = FileConverter.CleanReportFile(fullFilePath, Path.Combine(outputDir, baseFileName));
                AppendText($"[DEBUG] Cleaned file created: {Path.Combine(outputDir, baseFileName)}_clean.txt\r\n");
                AppendText($"[DEBUG] Clean JSON: {jsonResult}\r\n");
                AppendText($"[DEBUG] --- createReceipt Completed Successfully ---\r\n");

                // ----------------------------------------------------------
                // 8️⃣ Extract info and save to database (tblposmessagesparsed)
                // ----------------------------------------------------------
                var clientTuple = Utilities.ParseClientConnection(pClientEndPoint);
                string clientIP = clientTuple.ClientIP;
                int clientPort = clientTuple.ClientPort;

                string pMerchantName = "";                
                string pTID = "";
                string pMID = "";
                string pErrorMessage = "";
                string pErrorCode = "";

                // MerchantName
                pMerchantName = Utilities.GetTagValue(jsonResult, "Tag1");
                
                // TID and MID
                pTID = Utilities.GetValueFromJson(jsonResult, "TERMINAL TID:");
                pMID = Utilities.GetValueFromJson(jsonResult, "TERMINAL MID:");

                if (pMessageType.Equals(Enums.Enum.MessageType.SOFTWARE) || pMessageType.Equals(Enums.Enum.MessageType.HARDWARE))
                {
                    string tag10Value = Utilities.GetTagValue(jsonResult, "Tag10");
                    pErrorMessage = tag10Value;
                    pErrorCode = Utilities.ExtractIdFromTag(tag10Value, "Response Code");
                }

                string jsonDataHash = Utilities.ComputeMD5(jsonResult);
                AppendText($"[DEBUG] JSON Hash: [{jsonDataHash}]\r\n");

                Console.WriteLine($"Merchant Name: [{pMerchantName}]");                
                Console.WriteLine($"TID: [{pTID}]");
                Console.WriteLine($"MID: [{pMID}]");

                AppendText($"[DEBUG] HEADER INFO: Name:[{pMerchantName}]\r\n");

                AppendText($"[DEBUG] GET TID: [{pTID}] - MID: [{pMID}]\r\n");

                var result = FindErrorType(jsonResult);
                int oMessageTypeID = result.ErrorCode;
                string oMessageType = getMessageTypeByError(result.ErrorText);

                AppendText($"[DEBUG] GET oMessageTypeID: [{oMessageTypeID}] - oMessageType: [{oMessageType}] - Last Inserted ID: [{lastInsertedId}] \r\n");

                if (!oMessageType.Equals("UNKNOWN") && lastInsertedId > 0)
                {
                    AppendText("++++++++++++++++++++ PROCESSED POS PARSED MESSAGES ++++++++++++++++++++\r\n");
                    AppendText($"[POS INFO] Processing parsed POS message...\r\n");
                    AppendText($"[POS INFO] Message Type: [{oMessageType}]\r\n");
                    AppendText($"[POS INFO] Merchant: [{pMerchantName}]\r\n");
                    AppendText($"[POS INFO] TID: [{pTID}] | MID: [{pMID}]\r\n");
                    AppendText($"[POS INFO] Raw(ISO) Data Hash: [{mPOSMessages.DataHash}]\r\n");
                    AppendText($"[POS INFO] JSON Hash: [{jsonDataHash}]\r\n");
                    AppendText($"[POS INFO] Last Inserted ID: [{lastInsertedId}]\r\n");

                    // ---------------------------------------------------------------                   
                    // Delete duplicate or pending messages first
                    // ---------------------------------------------------------------   
                    AppendText("[POS INFO] Cleaning pending or duplicate messages...\r\n");                    
                    for (int attempt = 1; attempt <= retryCount; attempt++)
                    {
                        try
                        {
                            AppendText($"[POS INFO] Deleting duplicate POS messages... Attempt {attempt}\r\n");

                            await DeletePOSMessagesAsync(pTID, mPOSMessages.DataHash);
                            await Task.Delay(200); // add delay

                            AppendText("[POS SUCCESS] Duplicate POS messages deleted.\r\n");
                            break;
                        }
                        catch (MySqlException ex) when (ex.Number == deadlock_) // Deadlock
                        {
                            AppendText("[POS WARNING] Deadlock detected. Retrying...\r\n");

                            if (attempt == retryCount)
                                throw;

                            var rnd = new Random();
                            await Task.Delay(200 * attempt + rnd.Next(50, 150));
                        }
                        catch (Exception ex)
                        {
                            AppendText("[POS ERROR] Failed to delete POS messages.\r\n");
                            AppendText($"[POS ERROR] {ex.Message}\r\n");
                            AppendText($"{ex.StackTrace}\r\n");
                            break;
                        }
                    }
                    // ---------------------------------------------------------------                   
                    // Delete duplicate or pending messages first
                    // ---------------------------------------------------------------   

                    // Debugging Inserted ID
                    AppendText($"[DEBUG] Last Inserted ID #4: {mLastInserted.LastInsertedID}\r\n");                    
                    AppendText($"[DEBUG] Last Inserted ID #6: {lastInsertedId}\r\n");
                    
                    int pMessageID = lastInsertedId; // get last inserted id return from SavePOSMessagesAsync

                    // ---------------------------------------------------------------
                    // Saving POS Parse Message
                    // ---------------------------------------------------------------
                    POSMessagesParsed mPOSMessagesParsed = new POSMessagesParsed
                    {
                        MessageDate = Utilities.getCurrentDate(),
                        MessageTime = Utilities.getCurrentTime(),
                        MessageID = pMessageID,
                        ClientIP = clientIP,
                        ClientPort = clientPort,
                        MessageTypeID = oMessageTypeID,
                        MessageType = oMessageType,
                        JsonDataLength = jsonResult.Length,
                        JsonData = jsonResult,
                        JsonDataHash = jsonDataHash,
                        MerchantName = pMerchantName,
                        TID = pTID,
                        MID = pMID,
                        ErrorMessage = pErrorMessage,
                        ErrorCode = pErrorCode,
                        ProcessedAt = Utilities.getCurrentDateTime(),
                        RawDataHash = mPOSMessages.DataHash,
                        Notes = "Parsed messages from POS"
                    };

                    AppendText("++++++++++++++++++++ PROCESSED PARSED POS MESSAGES ++++++++++++++++++++\r\n");
                    AppendText("[POS INFO] Saving Parsed POS message...\r\n");                   
                    parsedLastInsertedId = 0;
                    for (int attempt = 1; attempt <= retryCount; attempt++)
                    {
                        try
                        {
                            parsedLastInsertedId = await SavePOSMessagesParseAsync(mPOSMessagesParsed);
                            await Task.Delay(200); // add delay

                            AppendText($"[PARSED POS MESSAGE] Last Inserted ID(parsedLastInsertedId): {parsedLastInsertedId}\r\n");

                            if (parsedLastInsertedId > 0)
                                AppendText("[DATABASE INFO] Success to save parsed POS message.\r\n");
                            else
                                AppendText("[DATABASE INFO] Failed to save parsed POS message.\r\n");

                            break; // success, exit retry loop
                        }
                        catch (MySqlException ex) when (ex.Number == deadlock_) // deadlock
                        {
                            AppendText($"[POS WARNING] Deadlock detected on parsed insert. Retrying attempt {attempt}...\r\n");

                            if (attempt == retryCount)
                            {
                                AppendText("[POS ERROR] Deadlock retry limit reached. Failed to save parsed POS message.\r\n");
                                AppendText($"{ex.Message}\r\n{ex.StackTrace}\r\n");
                                throw; // propagate after max retries
                            }

                            var rnd = new Random();
                            await Task.Delay(200 * attempt + rnd.Next(50, 150));
                        }
                        catch (Exception ex)
                        {
                            AppendText("[POS ERROR] Failed to save parsed POS message.\r\n");
                            AppendText($"{ex.Message}\r\n{ex.StackTrace}\r\n");
                            throw; // propagate other exceptions
                        }
                    }

                    AppendText("++++++++++++++++++++ PROCESSED PARSED POS MESSAGES ++++++++++++++++++++\r\n");

                    // ---------------------------------------------------------------
                    // Saving POS Parse Message
                    // ---------------------------------------------------------------

                    // ---------------------------------------------------------------
                    // Update POS message
                    // ---------------------------------------------------------------
                    AppendText("[POS INFO] Update POS messages...\r\n");                    
                    for (int attempt = 1; attempt <= retryCount; attempt++)
                    {
                        try
                        {
                            AppendText($"[POS INFO] Update POS messages... Attempt {attempt}\r\n");

                            await UpdatePOSMessagesAsync(pMessageID, getMessageTypeID(pMessageType), pMessageType, pTID, pMID, jsonResult);
                            await Task.Delay(200); // add delay

                            AppendText("[POS SUCCESS] Update POS messages.\r\n");
                            break;
                        }
                        catch (MySqlException ex) when (ex.Number == deadlock_) // Deadlock
                        {
                            AppendText("[POS WARNING] Deadlock detected during update. Retrying...\r\n");

                            if (attempt == retryCount)
                                throw;

                            var rnd = new Random();
                            await Task.Delay(200 * attempt + rnd.Next(50, 150));
                        }
                        catch (Exception ex)
                        {
                            AppendText("[POS ERROR] Failed to update POS messages.\r\n");
                            AppendText($"[POS ERROR] {ex.Message}\r\n");
                            AppendText($"{ex.StackTrace}\r\n");
                            break;
                        }
                    }
                    // ---------------------------------------------------------------
                    // Update POS message
                    // ---------------------------------------------------------------

                    AppendText("++++++++++++++++++++ PROCESSED POS PARSED MESSAGES ++++++++++++++++++++\r\n");
                }
                else
                {
                    AppendText("++++++++++++++++++++ REJECTED POS PARSED MESSAGES ++++++++++++++++++++\r\n");

                    AppendText($"[POS REJECTED] Unknown message type received.\r\n");
                    AppendText($"[POS REJECTED] Merchant: {pMerchantName}\r\n");                    
                    AppendText($"[POS REJECTED] TID: {pTID} | MID: {pMID}\r\n");
                    //AppendText($"[POS REJECTED] Clean JSON: {jsonResult}\r\n");

                    AppendText("++++++++++++++++++++ REJECTED POS PARSED MESSAGES ++++++++++++++++++++\r\n");

                }

                // ---------------------------------------------------------------
                // fillIncoming
                // ---------------------------------------------------------------
                fillIncoming(oMessageType, pMerchantName, pTID, pMID, mPOSMessages.DataHash, jsonResult);

            }
            catch (Exception ex)
            {
                AppendText($"[ERROR] Decryption failed: {ex.Message}\r\n");
            }
        }

        private void initResponse()
        {
            txtServRespTPDU.Text = "6001240803";
            txtServRespMTI.Text = "0211";
            txtServRespDE46.Text = "EX810-252819053";
            txtServRespDE39.Text = "00";
        }

        private async Task<int> SavePOSMessagesAsync(POSMessages mPOSMessages)
        {
            string sSQL = "";
            string logstring = "";

            var data = new
            {
                MessageDate = mPOSMessages.MessageDate,
                MessageTime = mPOSMessages.MessageTime,
                TerminalID = mPOSMessages.TerminalID,
                ClientIP = mPOSMessages.ClientIP,
                ClientPort = mPOSMessages.ClientPort,
                raw_data_length = mPOSMessages.RawDataLength,
                raw_data = mPOSMessages.RawData,
                encrypted_block_length = mPOSMessages.EncryptedBlockLength,
                encrypted_block = mPOSMessages.EncryptedBlock,
                data_hash = mPOSMessages.DataHash,
                ReceivedAt = mPOSMessages.ReceivedAt,
                Notes = mPOSMessages.Notes
            };

            sSQL = Utilities.Insert(data);

            if (string.IsNullOrEmpty(sSQL))
            {
                logstring = "[Func:SavePOSMessagesAsync]->[POS Message]: Database save failed.";
                AppendText($"{logstring}\r\n");
                Logs.Database(logstring);
                return 0;
            }

            //AppendText($"[Func:SavePOSMessagesAsync]->[POS Messages-SQL-Insert] [{sSQL}]\r\n");

            try
            {
                var result = await DbHelper.CallSpInsertCollectionMasterAsync(
                    "Insert",
                    "POS Messages",
                    sSQL
                );

                Console.WriteLine($"Error Message: {result.ErrorMessage}");
                Console.WriteLine($"Last Insert ID: {result.LastInsertID}");

                mLastInsert = new LastInserted
                {
                    LastInsertedID = result.LastInsertID,
                };

                if (result.LastInsertID > 0)                
                    logstring = $"[Func:SavePOSMessagesAsync]->[POS Message]: Database save completed successfully. Last inserted id is [{result.LastInsertID}]";                
                else                
                    logstring = $"[Func:SavePOSMessagesAsync]->[POS Message]: Database save failed.";                

                AppendText($"{logstring}\r\n");
                Logs.Database($"{logstring}\nLastInsertedID: {result.LastInsertID}\nSQL{sSQL}");

                // ✅ return ID instead of storing globally
                return result.LastInsertID;
            }
            catch (Exception ex)
            {
                logstring = $"[Func:SavePOSMessagesAsync]-> Exception: {ex.Message}";
                AppendText($"{logstring}\r\n");
                Logs.Database(logstring);

                return 0;
            }
        }

        private async Task<int> SavePOSMessagesParseAsync(POSMessagesParsed mPOSMessagesParsed)
        {
            string sSQL = "";
            string logstring = "";

            var data = new
            {
                MessageDate = mPOSMessagesParsed.MessageDate,
                MessageTime = mPOSMessagesParsed.MessageTime,
                MessageID = mPOSMessagesParsed.MessageID,
                ClientIP = mPOSMessagesParsed.ClientIP,
                ClientPort = mPOSMessagesParsed.ClientPort,
                MessageTypeID = mPOSMessagesParsed.MessageTypeID,
                MessageType = mPOSMessagesParsed.MessageType,
                MerchantName = mPOSMessagesParsed.MerchantName,
                TID = mPOSMessagesParsed.TID,
                MID = mPOSMessagesParsed.MID,
                JsonDataLength = mPOSMessagesParsed.JsonDataLength,
                JsonData = mPOSMessagesParsed.JsonData,
                JsonDataHash = mPOSMessagesParsed.JsonDataHash,
                ErrorMessage = mPOSMessagesParsed.ErrorMessage,
                ErrorCode = mPOSMessagesParsed.ErrorCode,
                ProcessedAt = mPOSMessagesParsed.ProcessedAt,
                RawDataHash = mPOSMessagesParsed.RawDataHash,
                Notes = mPOSMessagesParsed.Notes
            };

            sSQL = Utilities.Insert(data);

            if (sSQL.Length == 0)
            {
                logstring = "[Func:SavePOSMessagesParseAsync]-> Database save failed.";
                AppendText($"{logstring}\r\n");
                Logs.Database(logstring);
                return 0;
            }

            //AppendText($"[Func:SavePOSMessagesParseAsync]->SQL [{sSQL}]\r\n");

            var result = await DbHelper.CallSpInsertCollectionMasterAsync(
                "Insert",
                "POS Messages Parsed",
                sSQL
            );

            Console.WriteLine($"Error Message: {result.ErrorMessage}");
            Console.WriteLine($"Last Insert ID: {result.LastInsertID}");

            mLastInsert = new LastInserted
            {
                LastInsertedID = result.LastInsertID,
            };

            if (result.LastInsertID > 0)
                logstring = $"[Func:SavePOSMessagesParseAsync]-> Database save completed successfully. Last inserted id is [{result.LastInsertID}]";
            else
                logstring = $"[Func:SavePOSMessagesParseAsync]-> Database save failed.";

            AppendText($"{logstring}\r\n");
            Logs.Database($"{logstring}\nLastInsertedID: {result.LastInsertID}\nSQL{sSQL}");

            return result.LastInsertID;
        }
        
        private async Task DeletePOSMessagesAsync(string pTerminalTID, string pHashData)
        {
            string sSearchValue = "";
            string logstring = "";
            int affectedRows = 0;
            
            sSearchValue = $"{pTerminalTID}|{pHashData}";

            AppendText($"[Func:DeletePOSMessagesAsync]->[Delete Pending POS Messages Search Value] [{sSearchValue}]\r\n");

            Utilities.parseDelimitedString(sSearchValue, '|', 0);

            try
            {
                affectedRows = await DbHelper.CallSpDeleteCollectionDetailAsync(
                "Delete",
                "Pending POS Message",
                sSearchValue
                );

                logstring = $"[Func:DeletePOSMessagesAsync]->[Pending POS Message Deletion]: Pending POS message deleted successfully. Affected rows is [{affectedRows}]";
                AppendText($"{logstring}\r\n");
                Logs.Database($"{logstring}");
            }
            catch (Exception ex)
            {
                logstring = $"[Func:DeletePOSMessagesAsync]->[Pending POS Message Deletion]: Failed to delete pending POS message.\nError: {ex.Message}";
                AppendText($"{logstring}\r\n");
                Logs.Database(logstring);

                throw; // rethrow the exception so the outer retry handler.
            }
        }

        private async Task UpdatePOSMessagesAsync(int pMessageID, int pMessageTypeID, string pMessageType, string pTerminalTID, string pTerminalMID, string pJSONData)
        {
            string sSearchValue = "";
            string logstring = "";
            int affectedRows = 0;
            
            sSearchValue = $"{pMessageID}|{pMessageTypeID}|{pMessageType}|{pTerminalTID}|{pTerminalMID}|{pJSONData}";

            AppendText($"[Func:UpdatePOSMessagesAsync]->[Update POS Messages Search Value] [{sSearchValue}]\r\n");

            Utilities.parseDelimitedString(sSearchValue, '|', 0);

            try
            {
                affectedRows = await DbHelper.CallSpUpdateCollectionDetailAsync(
                "Update",
                "POS Message",
                sSearchValue
                );

                logstring = $"[Func:UpdatePOSMessagesAsync]->[Update POS Message]: Update POS message successfully. Affected rows is [{affectedRows}]";
                AppendText($"{logstring}\r\n");
                Logs.Database($"{logstring}");
            }
            catch (Exception ex)
            {
                logstring = $"[Func:UpdatePOSMessagesAsync]->[Update POS Message]: Failed to update POS message.\nError: {ex.Message}";
                AppendText($"{logstring}\r\n");
                Logs.Database(logstring);

                throw; // rethrow the exception so the outer retry handler.
            }
        }

        private void btnClearParsed_Click(object sender, EventArgs e)
        {
            rtbParsed.Clear();
        }

        private void DumpIsoMessage(Iso8583Message iso)
        {
            if (iso == null) return;

            AppendTextParsed("[INFO] --DumpIsoMessage--\r\n");
            AppendTextParsed("[INFO] Iso8583Message Details:\r\n");
            AppendTextParsed("--------------------------------------------\r\n");

            AppendTextParsed($"TPDU: {iso.TPDU}\r\n");
            AppendTextParsed($"MTI : {iso.MTI}\r\n");
            AppendTextParsed($"Bitmap Primary  : {iso.BitmapPrimary}\r\n");
            AppendTextParsed($"Bitmap Secondary: {iso.BitmapSecondary ?? "(none)"}\r\n");

            AppendTextParsed("--------------------------------------------\r\n");

            // Dump all fields present in bitmap
            AppendTextParsed("[INFO] Dump all fields present in bitmap:\r\n");
            AppendTextParsed($"Bitmap Primary Fields:{iso.DumpFields(iso.BitmapPrimary)}\r\n");
            AppendTextParsed($"Bitmap Secondary Fields:{iso.DumpFields(iso.BitmapSecondary)}\r\n");

            // Key fields (retrieve from Fields dictionary)
            AppendTextParsed("[INFO] Key fields (retrieve from Fields dictionary):\r\n");
            AppendTextParsed($"PAN           : {iso.GetFieldValue(2)} | Offset: {iso.GetFieldOffset(2)}\r\n");
            AppendTextParsed($"ProcessingCode: {iso.GetFieldValue(3)} | Offset: {iso.GetFieldOffset(3)}\r\n");
            AppendTextParsed($"Amount        : {iso.GetFieldValue(4)} | Offset: {iso.GetFieldOffset(4)}\r\n");
            AppendTextParsed($"TransmissionDT: {iso.GetFieldValue(7)} | Offset: {iso.GetFieldOffset(7)}\r\n");
            AppendTextParsed($"STAN          : {iso.GetFieldValue(11)} | Offset: {iso.GetFieldOffset(11)}\r\n");
            AppendTextParsed($"LocalTime     : {iso.GetFieldValue(12)} | Offset: {iso.GetFieldOffset(12)}\r\n");
            AppendTextParsed($"LocalDate     : {iso.GetFieldValue(13)} | Offset: {iso.GetFieldOffset(13)}\r\n");
            AppendTextParsed($"ExpiryDate    : {iso.GetFieldValue(14)} | Offset: {iso.GetFieldOffset(14)}\r\n");
            AppendTextParsed($"RetrievalRef  : {iso.GetFieldValue(37)} | Offset: {iso.GetFieldOffset(37)}\r\n");
            AppendTextParsed($"TerminalID    : {iso.GetFieldValue(41)} | Offset: {iso.GetFieldOffset(41)}\r\n");
            AppendTextParsed($"MerchantID    : {iso.GetFieldValue(42)} | Offset: {iso.GetFieldOffset(42)}\r\n");
            AppendTextParsed($"AdditionalData: {iso.GetFieldValue(48)} | Offset: {iso.GetFieldOffset(48)}\r\n");

            AppendTextParsed("--------------------------------------------\r\n");
        }

        private int GetRawDataLength(string rawData)
        {
            if (string.IsNullOrWhiteSpace(rawData) || rawData.Length < 4)
                return 0;

            string lenHeader = rawData.Substring(0, 4); // first 2 bytes
            int msgLen = 0;

            try
            {
                // Try to parse as HEX first
                if (int.TryParse(lenHeader, System.Globalization.NumberStyles.HexNumber, null, out msgLen))
                {
                    // Heuristic: if parsed length is larger than remaining data, assume BCD
                    int remainingHexLength = rawData.Length - 4;
                    if (msgLen * 2 > remainingHexLength)
                    {
                        // Likely BCD: treat each nibble as digit
                        msgLen = int.Parse(lenHeader); // BCD is already numeric
                        AppendText($"[DEBUG] Length Header assumed BCD: {lenHeader} => {msgLen}\r\n");
                    }
                    else
                    {
                        AppendText($"[DEBUG] Length Header assumed HEX: {lenHeader} => {msgLen}\r\n");
                    }
                }
                else
                {
                    // Fallback: treat as BCD if HEX parsing fails
                    msgLen = int.Parse(lenHeader);
                    AppendText($"[DEBUG] Length Header fallback BCD: {lenHeader} => {msgLen}\r\n");
                }
            }
            catch (Exception ex)
            {
                AppendText($"[EXCEPTION] GetRawDataLengthAuto failed: {ex.Message}\r\n");
                msgLen = 0;
            }

            return msgLen;
        }

        private bool IsBypassMessage(string pTpdu, string pMti, string pBitmap)
        {
            Console.WriteLine("Checking if message should be bypassed...");
            Console.WriteLine($"TPDU = {pTpdu}, MTI = {pMti}, Bitmap = {pBitmap}");

            AppendText($"[BYPASS] TPDU = {pTpdu}, MTI = {pMti}, Bitmap = {pBitmap}\r\n");

            // Normalize input (uppercase + trimmed)
            pTpdu = (pTpdu ?? "").Trim().ToUpper();
            pMti = (pMti ?? "").Trim().ToUpper();
            pBitmap = (pBitmap ?? "").Trim().ToUpper();

            // === Define the one known bypass combination ===
            const string BYPASS_TPDU = "600803012402";
            const string BYPASS_MTI = "0150";
            const string BYPASS_BITMAP = "3C00000CC4007E04";

            // === Perform exact match ===
            bool tpduMatch = pTpdu == BYPASS_TPDU;
            bool mtiMatch = pMti == BYPASS_MTI;
            bool bitmapMatch = pBitmap == BYPASS_BITMAP;

            Console.WriteLine($"[CHECK] TPDU match = {tpduMatch}, MTI match = {mtiMatch}, Bitmap match = {bitmapMatch}");
            AppendText($"[CHECK] TPDU match = {tpduMatch}, MTI match = {mtiMatch}, Bitmap match = {bitmapMatch}\r\n");

            if (tpduMatch && mtiMatch && bitmapMatch)
            {
                Console.WriteLine($"[BYPASS] Matched exact rule: Network Management Response (TPDU={BYPASS_TPDU}, MTI={BYPASS_MTI}, Bitmap={BYPASS_BITMAP})");
                AppendText($"[BYPASS] Matched exact rule: Network Management Response (TPDU={BYPASS_TPDU}, MTI={BYPASS_MTI}, Bitmap={BYPASS_BITMAP})\r\n");
                return true;
            }

            Console.WriteLine("[BYPASS] No match found. Message will be processed normally.");
            AppendText($"[BYPASS] No match found. Message will be processed normally.\r\n");

            return false;
        }

        private int getMessageTypeID(string pMessageType)
        {
            int pOutput = 0;

            switch (pMessageType)
            {
                case Enums.Enum.MessageType.SOFTWARE:
                    pOutput = Enums.Enum.MessageIDType.SOFTWARE;
                    break;
                case Enums.Enum.MessageType.HARDWARE:
                    pOutput = Enums.Enum.MessageIDType.HARDWARE;
                    break;
                case Enums.Enum.MessageType.REPORT:
                    pOutput = Enums.Enum.MessageIDType.REPORT;
                    break;                    
            }
                        
            return pOutput;
        }

        private class ErrorResult
        {
            public string ErrorText { get; set; }
            public int ErrorCode { get; set; }
        }

        private ErrorResult FindErrorType(string json)
        {
            var errorMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "SOFTWARE ERROR", 1 },
            { "HARDWARE ERROR", 2 },
            { "FULL TESTING REPORTS", 3 }
        };

            JObject obj = JObject.Parse(json);

            foreach (var property in obj.Properties())
            {
                string value = property.Value.ToString();

                foreach (var kvp in errorMap)
                {
                    if (value.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return new ErrorResult
                        {
                            ErrorText = kvp.Key,
                            ErrorCode = kvp.Value
                        };
                    }
                }
            }

            // Return default if no match
            return new ErrorResult
            {
                ErrorText = "UNKNOWN",
                ErrorCode = 0
            };
        }

        private string getMessageTypeByError(string pMessageError)
        {
            string pOutput = "UNKNOWN";

            switch (pMessageError)
            {
                case Enums.Enum.MessageErrorType.SOFTWARE_ERROR:
                    pOutput = Enums.Enum.MessageType.SOFTWARE;
                    break;
                case Enums.Enum.MessageErrorType.HARDWARE_ERROR:
                    pOutput = Enums.Enum.MessageType.HARDWARE;
                    break;
                case Enums.Enum.MessageErrorType.REPORT_ERROR:
                    pOutput = Enums.Enum.MessageType.REPORT;
                    break;
            }

            return pOutput;
        }

        private void Log(string msg)
        {
            Console.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}");
        }

        private int getLastInsertedData()
        {
            if (mLastInsert == null)
                return 0;

            return mLastInsert.LastInsertedID;
        }

        async private void chkHoldResp_CheckedChanged(object sender, EventArgs e)
        {
            if (chkHoldResp.Checked)
            {
                txtResponseStatus.ForeColor = Color.Red;
                txtResponseStatus.Text = "RESPONSE ON-HOLD";
            }
            else
            {
                txtResponseStatus.ForeColor = Color.Green;
                txtResponseStatus.Text = "RESPONSE ACTIVE";
            }
        }

        private void fillIncoming(string pMessageType, string pMerchantName, string pTID,
                          string pMID, string pRawDataHash, string pJSONData)
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() =>
                {
                    UpdateIncomingUI(pMessageType, pMerchantName, pTID, pMID, pRawDataHash, pJSONData);
                }));
            }
            else
            {
                UpdateIncomingUI(pMessageType, pMerchantName, pTID, pMID, pRawDataHash, pJSONData);
            }
        }

        private void UpdateIncomingUI(string pMessageType, string pMerchantName, string pTID,
                                      string pMID, string pRawDataHash, string pJSONData)
        {
            txtMessageType.ForeColor = (pMessageType == "UNKNOWN") ? Color.Red : Color.Green;
            txtMessageType.Text = pMessageType ?? "";
            txtMessageTime.Text = DateTime.Now.ToString("HH:mm:ss");

            txtMerchantName.Text = pMerchantName ?? "";
            txtTID.Text = pTID ?? "";
            txtMID.Text = pMID ?? "";
            txtHashData.Text = pRawDataHash ?? "";

            rtbReport.Text = pJSONData ?? "";

            rtbReport.SelectionStart = 0;
            rtbReport.ScrollToCaret();

            rtbReport.Refresh();
        }

        private void btnGenerateReceipt_Click(object sender, EventArgs e)
        {
            string hexEncrypted = rtbEncryptedBlock.Text;
            string PAN = txtPAN.Text;
            string ExpiryDate = txtExpiry.Text;
            string TID = txtTerminalID.Text;
            string MasterKey = txtMasterKey.Text;
            string pClientEndPoint = "";
            string pMessageType = "";

            // Check for required values
            if (string.IsNullOrWhiteSpace(hexEncrypted))
            {
                MessageBox.Show("Encrypted block is empty.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                rtbEncryptedBlock.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(PAN))
            {
                MessageBox.Show("PAN is empty.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPAN.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(ExpiryDate))
            {
                MessageBox.Show("Expiry Date is empty.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtExpiry.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(TID))
            {
                MessageBox.Show("Terminal ID is empty.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtTerminalID.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(MasterKey))
            {
                MessageBox.Show("Master Key is empty.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtMasterKey.Focus();
                return;
            }

            AppendText($"[DEBUG] Encrypted length: [{hexEncrypted.Length}]\r\n");
            AppendText($"[DEBUG] Encrypted: [{hexEncrypted}]\r\n");
            AppendText($"[DEBUG] Key PAN: [{PAN}]\r\n");
            AppendText($"[DEBUG] Key ExpiryDate: [{ExpiryDate}]\r\n");
            AppendText($"[DEBUG] Key TID: [{TID}]\r\n");
            AppendText($"[DEBUG] Key HEX: [{MasterKey}]\r\n");

            // 1️⃣ Convert HEX to bytes
            byte[] key = HexStringToBytesFast(MasterKey);
            AppendText($"[DEBUG]Master key length = {key.Length}\r\n");
            AppendText($"[DEBUG]Master key bytes  = {BitConverter.ToString(key)}\r\n");

            byte[] encryptedBytes = HexStringToBytesFast(hexEncrypted);
            AppendText($"[DEBUG]Encrypted block length = {encryptedBytes.Length}\r\n");
            AppendText($"[DEBUG]Encrypted block bytes  = {BitConverter.ToString(encryptedBytes)}\r\n");

            // 1️⃣a Ensure encryptedBytes length is multiple of 8 for 3DES ECB
            int remainder = encryptedBytes.Length % 8;
            if (remainder != 0)
            {
                int newLen = encryptedBytes.Length + (8 - remainder);
                Array.Resize(ref encryptedBytes, newLen); // pads with 0x00
                AppendText($"[DEBUG] Padded encrypted bytes to {newLen} (multiple of 8)\r\n");
            }

            // 2️⃣ 3DES ECB decryption
            AppendText("[DEBUG] Starting 3DES decryption (ECB, NoPadding)...\r\n");
            byte[] decryptedBytes;
            using (TripleDESCryptoServiceProvider tdes = new TripleDESCryptoServiceProvider())
            {
                tdes.Key = key;
                tdes.Mode = CipherMode.ECB;
                tdes.Padding = PaddingMode.None;

                using (ICryptoTransform decryptor = tdes.CreateDecryptor())
                {
                    decryptedBytes = decryptor.TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);
                }
            }
            AppendText("[DEBUG] 3DES decryption complete.\r\n");
            AppendText($"[DEBUG] Decrypted bytes length: {decryptedBytes.Length}\r\n");

            byte[] finalBytes = decryptedBytes;

            // 2️⃣a Trim repeating 8-byte ECB padding blocks
            int trimIndex = finalBytes.Length;
            if (trimIndex >= 8)
            {
                byte[] lastBlock = finalBytes.Skip(trimIndex - 8).Take(8).ToArray();
                while (trimIndex >= 8 && finalBytes.Skip(trimIndex - 8).Take(8).SequenceEqual(lastBlock))
                {
                    trimIndex -= 8;
                }
                if (trimIndex != finalBytes.Length)
                {
                    finalBytes = finalBytes.Take(trimIndex).ToArray();
                    AppendText($"[DEBUG] Trimmed repeating ECB padding. New length: {finalBytes.Length}\r\n");
                }
            }

            // 3️⃣ Check for GZIP compression
            if (finalBytes.Length >= 3 && finalBytes[0] == 0x1F && finalBytes[1] == 0x8B && finalBytes[2] == 0x08)
            {
                AppendText("[DEBUG] GZIP header detected. Attempting decompression...\r\n");
                try
                {
                    using (MemoryStream ms = new MemoryStream(finalBytes))
                    using (GZipStream gzip = new GZipStream(ms, CompressionMode.Decompress))
                    using (MemoryStream outMs = new MemoryStream())
                    {
                        gzip.CopyTo(outMs);
                        finalBytes = outMs.ToArray();
                    }
                    AppendText($"[DEBUG] GZIP decompression complete. Decompressed size: {finalBytes.Length} bytes\r\n");
                }
                catch (Exception ex)
                {
                    AppendText($"[ERROR] GZIP decompression failed: {ex.Message}. Using raw decrypted bytes.\r\n");
                }
            }
            else
            {
                AppendText("[DEBUG] No GZIP compression detected.\r\n");
            }

            // 4️⃣ Detect file type and save in LOGS folder
            string timestamp = DateTime.Now.ToString("yyyyMMdd");
            string safeClientEndPoint = pClientEndPoint.Replace(":", "_").Replace(".", "_");
            string outputDir = @"C:\CASTLESTECH_HBL\RECEIPTS";

            // Ensure directory exists
            if (!Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            string baseFileName = $"{pMessageType}_{safeClientEndPoint}_{timestamp}_";
            string fullFilePath;
            bool isText = true;

            if (finalBytes.Length >= 4)
            {
                if (finalBytes[0] == 0xFF && finalBytes[1] == 0xD8)
                {
                    fullFilePath = Path.Combine(outputDir, $"{baseFileName}.jpg");
                    isText = false;
                }
                else if (finalBytes[0] == 0x89 && finalBytes[1] == 0x50)
                {
                    fullFilePath = Path.Combine(outputDir, $"{baseFileName}.png");
                    isText = false;
                }
                else
                {
                    fullFilePath = Path.Combine(outputDir, $"{baseFileName}.txt");
                    isText = true;
                }
            }
            else
            {
                fullFilePath = Path.Combine(outputDir, $"{baseFileName}.bin");
                isText = false;
            }

            AppendText($"[DEBUG] Output file: {fullFilePath}, IsText: {isText}\r\n");

            // 5️⃣ Trim trailing nulls for text
            if (isText)
            {
                int length = finalBytes.Length;
                while (length > 0 && finalBytes[length - 1] == 0x00) length--;
                finalBytes = finalBytes.Take(length).ToArray();
                AppendText($"[DEBUG] Trimmed trailing nulls. Final length: {finalBytes.Length}\r\n");
            }

            // 6️⃣ Save output file
            File.WriteAllBytes(fullFilePath, finalBytes);
            AppendText($"[DEBUG] Output file saved: {fullFilePath} ({finalBytes.Length} bytes)\r\n");

            // 7️⃣ Clean and convert output file
            string jsonResult = FileConverter.CleanReportFile(fullFilePath, Path.Combine(outputDir, baseFileName));
            AppendText($"[DEBUG] Cleaned file created: {Path.Combine(outputDir, baseFileName)}_clean.txt\r\n");
            AppendText($"[DEBUG] Clean JSON: {jsonResult}\r\n");
        }

        private void tmrDateTime_Tick(object sender, EventArgs e)
        {
            string pAppsName = @"C:\CASTLESTECH_HBL\MONITORING\HostBridgeListener.application";
            string pRestartTime = txtRestartTime.Text;

            DisplayDateTime();

            DateTime restartTime = DateTime.Parse(pRestartTime);

            if (!hasRestarted &&
                DateTime.Now.Hour == restartTime.Hour &&
                DateTime.Now.Minute == restartTime.Minute &&
                DateTime.Now.Second == restartTime.Second)
            {
                hasRestarted = true;

                try
                {
                    // Run the application again
                    Process.Start(pAppsName);

                    // Close current app
                    Application.Exit();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Restart failed: " + ex.Message);
                }
            }

            // Reset flag after time passed
            if (DateTime.Now.Hour == 0 && DateTime.Now.Minute == 0)
            {
                hasRestarted = false;
            }
        }

        public void DisplayDateTime()
        {
            lblDateTime.Text = "Date/Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private void btnGetEncryptedBlock_Click(object sender, EventArgs e)
        {
            // Validate raw data
            if (string.IsNullOrWhiteSpace(rtbRawData.Text))
            {
                MessageBox.Show("Please enter raw data.", "Input Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                rtbRawData.Focus();
                return;
            }

            string rawData = rtbRawData.Text;

            string searchKey = Utilities.FindSearchKey(rtbRawData.Text, Utilities.searchKeyMap);

            if (searchKey == null)
            {
                AppendText("[ERROR] No valid search key found in raw data.\r\n");
                return; // exit early
            }

            // Get the encrypted block
            var result = EncryptedBlockHelper.GetEncryptedBlock(rawData, searchKey, searchHeaderKey, AppendText);

            if (result == null)
            {
                AppendText($"[ERROR] Failed to extract EncryptedBlock for keys: {string.Join(", ", Utilities.searchKeyMap)}\r\n");
                return; // exit early to avoid null reference
            }

            // Debug output
            EncryptedBlockHelper.DebugPrintBlock(result);

            // Populate UI
            rtbEncryptedBlock.Clear();
            rtbEncryptedBlock.Text = result.EncryptedBlock;

            txtPAN.Text = result.PAN;
            txtExpiry.Text = result.Expiry;
            txtTerminalID.Text = searchKey;

            txtMasterKey.Text = Utilities.getMasterKey(txtPAN.Text, txtExpiry.Text, searchKey);
        }
        
        private async Task SendResponseAsync(
        NetworkStream stream,
        string clientEndPoint,
        string rawHex,
        string messageType,
        string ip,
        int port,
        string correlationId)
        {
            try
            {
                // Build the response bytes
                byte[] finalResponse = BuildResponse(messageType);

                // Send response to client
                await SafeWriteAsync(stream, finalResponse);

                // Convert to hex for logging
                string responseHex = BitConverter.ToString(finalResponse).Replace("-", "");

                AppendText("++++++++++++++++++++ REQUEST/RESPONSE ISO MESSAGE ++++++++++++++++++++\r\n");

                // Debug Message Type
                AppendText($"[DEBUG] [{Utilities.getCurrentDateTime()}] MessageType: {messageType}\r\n");

                // Debug request
                AppendText($"[DEBUG] [{Utilities.getCurrentDateTime()}] Receive request from {clientEndPoint}: ({rawHex.Length} bytes) [{rawHex}]\r\n");

                // Debug response
                AppendText($"[DEBUG] [{Utilities.getCurrentDateTime()}] Sent response to {clientEndPoint}: ({finalResponse.Length} bytes) [{responseHex}]\r\n");

                AppendText("++++++++++++++++++++ REQUEST/RESPONSE ISO MESSAGE ++++++++++++++++++++\r\n");

                // Log the response
                Logs.Response(responseHex);

                // Save to database
                await AddMessageRowAsync(ip, port, rawHex, responseHex, correlationId);
            }
            catch (Exception ex)
            {
                AppendText($"[ERROR] Failed to send response to {clientEndPoint}: {ex.Message}\r\n");
            }
            
        }

        // -------------------------------------------------
        // -------------------------------------------------
        public void AddMessage(string ip, int port, string iso, string cid)
        {
            if (lvwIncomingPOSMessages.InvokeRequired)
            {
                lvwIncomingPOSMessages.Invoke(new Action(() => AddMessage(ip, port, iso, cid)));
                return;
            }

            var item = new ListViewItem(ip);            
            item.SubItems.Add(port.ToString());
            item.SubItems.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            item.SubItems.Add(iso);
            item.SubItems.Add(cid);

            lvwIncomingPOSMessages.Items.Insert(0, item);
            line++;
        }

        public void UpdateQueueStats()
        {
            if (lblQueueSize.InvokeRequired)
            {
                lblQueueSize.Invoke(new Action(UpdateQueueStats));
                return;
            }

            lblQueueSize.Text = MessagePipeline.Queue.Count.ToString();
        }

        public void IncrementMessagesProcessed()
        {
            Interlocked.Increment(ref messagesProcessed);
            if (lblMessagesProcessed.InvokeRequired)
            {
                lblMessagesProcessed.Invoke(new Action(() =>
                    lblMessagesProcessed.Text = messagesProcessed.ToString()));
            }
            else
            {
                lblMessagesProcessed.Text = messagesProcessed.ToString();
            }
        }

        public void UpdateActiveWorkers(int workerCount)
        {
            if (lblActiveWorkers.InvokeRequired)
                lblActiveWorkers.Invoke(new Action(() => UpdateActiveWorkers(workerCount)));
            else
                lblActiveWorkers.Text = workerCount.ToString();
        }

        public void IncrementDiagnosticCount()
        {
            Interlocked.Increment(ref diagnosticCount);

            if (lblDiagnosticCount.InvokeRequired)
            {
                lblDiagnosticCount.Invoke(new Action(() =>
                    lblDiagnosticCount.Text = diagnosticCount.ToString()));
            }
            else
            {
                lblDiagnosticCount.Text = diagnosticCount.ToString();
            }
        }

        public void IncrementTransactionCount()
        {
            Interlocked.Increment(ref transactionCount);

            if (lblTransCount.InvokeRequired)
            {
                lblTransCount.Invoke(new Action(() =>
                    lblTransCount.Text = transactionCount.ToString()));
            }
            else
            {
                lblTransCount.Text = transactionCount.ToString();
            }
        }

        public void IncrementQueueCapacity()
        {
            Interlocked.Increment(ref queueCapacity);
            UpdateQueueCapacity();
        }

        public void UpdateQueueCapacity()
        {
            if (lblQueueCapacity.InvokeRequired)
            {
                lblQueueCapacity.Invoke(new Action(UpdateQueueCapacity));
                return;
            }

            lblQueueCapacity.Text = queueCapacity.ToString();
        }

        private async Task UpdateProactiveCountAsync()
        {
            if ((DateTime.Now - lastProactiveUpdate).TotalSeconds < 1)
                return; // skip frequent updates

            lastProactiveUpdate = DateTime.Now;

            int total = await DbHelper.GetTotalProactiveAsync();

            if (lblProactiveCount.InvokeRequired)
                lblProactiveCount.Invoke(new Action(() => lblProactiveCount.Text = total.ToString()));
            else
                lblProactiveCount.Text = total.ToString();
        }

        private async void tmrRefresh_Tick(object sender, EventArgs e)
        {
            lblActiveConnections.Text = activeConnections.ToString();
            lblMessagesPerSecond.Text = messagesReceivedThisSecond.ToString();
            lblQueueSize.Text = MessagePipeline.Queue.Count.ToString();            
            lblActiveWorkers.Text = manager.WorkerCount.ToString();
            lblMessagesProcessed.Text = messagesProcessed.ToString();
            
            messagesReceivedThisSecond = 0;
        }

        private void trmSockets_Tick(object sender, EventArgs e)
        {
            lblActiveConnections.Text = activeConnections.ToString();
            lblMessagesPerSecond.Text = messagesReceivedThisSecond.ToString();

            messagesReceivedThisSecond = 0; // reset counter each second
        }

        private async void btnSimulate_Click(object sender, EventArgs e)
        {
            string ip = txtServerIP.Text;
            int port = int.Parse(txtServerPort.Text);

            using (TcpClient client = new TcpClient())
            {
                await client.ConnectAsync(ip, port);
                NetworkStream stream = client.GetStream();

                string message = rtbSimulate.Text;

                // Convert to bytes
                byte[] data = Encoding.ASCII.GetBytes(message);

                // ===== DEBUG START =====
                Console.WriteLine("===== DEBUG MESSAGE =====");

                // 1. Raw string
                Console.WriteLine("Raw Message:");
                Console.WriteLine(message);

                // 2. Length
                Console.WriteLine($"Length (chars): {message.Length}");
                Console.WriteLine($"Length (bytes): {data.Length}");

                // 3. Byte values
                Console.WriteLine("Byte Array:");
                Console.WriteLine(string.Join(", ", data));

                // 4. HEX view (VERY useful for POS/ISO)
                string hex = BitConverter.ToString(data).Replace("-", " ");
                Console.WriteLine("HEX:");
                Console.WriteLine(hex);

                Console.WriteLine("=========================");
                // ===== DEBUG END =====

                await stream.WriteAsync(data, 0, data.Length);
                await stream.FlushAsync();

                Console.WriteLine("Sent single message");
            }
        }

        public void RemoveMessageByCID(string cid)
        {
            if (lvwIncomingPOSMessages.InvokeRequired)
            {
                lvwIncomingPOSMessages.Invoke(new Action(() => RemoveMessageByCID(cid)));
                return;
            }

            var item = lvwIncomingPOSMessages.Items.Cast<ListViewItem>()
                          .FirstOrDefault(i => i.SubItems[5].Text == cid);

            if (item != null)
                lvwIncomingPOSMessages.Items.Remove(item);
        }

        private async void tmrProactive_Tick(object sender, EventArgs e)
        {
            await UpdateProactiveCountAsync();
        }

        private async Task autoRunApps()
        {
            if (chkAutoStart.Checked)
            {
                int maxRetries = 10;
                int attempt = 0;

                while (attempt < maxRetries)
                {
                    try
                    {
                        AppendText($"[{Utilities.getCurrentDateTime()}] Attempt {attempt + 1}: Starting listener...\r\n");

                        if (btnListen.Text.Equals("▶ Start Listening") || !isRunning)
                        {
                            btnListen_Click(this, EventArgs.Empty);
                            await Task.Delay(1000);

                            if (isRunning)
                            {
                                AppendText($"[{Utilities.getCurrentDateTime()}] Listener started successfully.\r\n");
                                break;
                            }
                        }
                        else
                        {
                            AppendText($"[{Utilities.getCurrentDateTime()}] Listener already running.\r\n");
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        AppendText($"[{Utilities.getCurrentDateTime()}] Attempt {attempt + 1} failed: {ex.Message}\r\n");
                    }

                    attempt++;
                }

                if (!isRunning)
                {
                    AppendText($"[{Utilities.getCurrentDateTime()}] Failed to start listener after {maxRetries} attempts.\r\n");
                }
            }
        }

        private async void frmMain_Activated(object sender, EventArgs e)
        {
            await autoRunApps(); // check auto run
        }
    }
}
