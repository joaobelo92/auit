using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AUIT.AdaptationObjectives.Definitions;
using AUIT.Solvers;
using NetMQ;
using NetMQ.Sockets;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AUIT.Extras
{
    public class PythonServer
    {
        private static PythonServer _instance;
        private List<IAsyncSolver> _solvers;
        
        private NetMQRuntime _serverRuntime;
        private NetMQRuntime _clientRuntime;
        private readonly Thread _serverThread;
        private Thread _clientThread;

        private Dictionary<string, AUIT> _managers;
        
        private PythonServer()
        {
            _solvers = new List<IAsyncSolver>();
            _managers = new Dictionary<string, AUIT>();
            _serverThread = new Thread(Networking);
            _serverThread.Start();
            
        }

        public static PythonServer GetInstance()
        {
            return _instance ??= new PythonServer();
        }

        private static readonly JsonSerializerSettings SerializerSettings = new()
        {
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        };

        public void BindSolver(IAsyncSolver solver)
        {
            lock (_solvers)
                _solvers.Add(solver);
        }

        public void UnbindSolver(IAsyncSolver solver)
        {
            int remaining;
            lock (_solvers)
            {
                _solvers.Remove(solver);
                remaining = _solvers.Count;
            }
            if (remaining == 0)
            {
                _serverRuntime.Dispose();
                NetMQConfig.Cleanup(false);
                if (_serverThread.IsAlive)
                    _serverThread.Join();
            }
        }
        
        void Networking()
        {
            using (_serverRuntime = new NetMQRuntime())
            {
                Debug.Log("attempting to start server");
                _serverRuntime.Run(ServerAsync()); 
            }
                
            async Task ServerAsync()
            {
                AsyncIO.ForceDotNet.Force();
                using var server = new ResponseSocket("tcp://*:5556");
                Debug.Log("server started");
                        
                while (true)
                {
                    string message;
                    (message, _) = await server.ReceiveFrameStringAsync();

                    // A REP socket must answer every request before it can receive the next one,
                    // so failures are reported to the Python solver as an error response
                    string reply;
                    try
                    {
                        reply = HandleRequest(message);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        reply = ErrorReply(e.Message);
                    }
                    server.SendFrame(reply);
                }
            }
        }

        private string HandleRequest(string message)
        {
            if (string.IsNullOrEmpty(message))
                return ErrorReply("Empty request");

            switch (message[0])
            {
                case 'E':
                    EvaluationRequest evaluationRequest =
                        JsonConvert.DeserializeObject<EvaluationRequest>(message.Substring(1), SerializerSettings);
                    string managerId = evaluationRequest.manager_id;
                    AUIT manager;
                    lock (_solvers)
                        manager = _solvers.FirstOrDefault(s => s.Auit != null && s.Auit.Id == managerId)?.Auit;
                    if (manager == null)
                        return ErrorReply($"No solver is bound for manager {managerId}");

                    var evaluationResponse = new EvaluationResponse
                    {
                        costs = manager.EvaluateLayouts(evaluationRequest)
                    };
                    return "e" + JsonConvert.SerializeObject(evaluationResponse, SerializerSettings);
                default:
                    return ErrorReply($"Unknown request type '{message[0]}'");
            }
        }

        // Matches networking.messages.ErrorResponse ("x") of the Python solver
        private static string ErrorReply(string error)
        {
            return "x" + JsonConvert.SerializeObject(new { error });
        }
    }
    
    
}