#if UNITY_EDITOR
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.CSharp;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Local code-execution bridge for editor automation (127.0.0.1:6401).
/// POST body = C# statements (method body). Response = JSON.
/// </summary>
[InitializeOnLoad]
public static class OpencodeBridge
{
    const int Port = 6401;

    static HttpListener listener;
    static Thread thread;
    static readonly Queue<Action> queue = new Queue<Action>();
    static readonly object gate = new object();

    static OpencodeBridge()
    {
        try
        {
            listener = new HttpListener();
            listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
            listener.Start();

            thread = new Thread(Loop) { IsBackground = true, Name = "OpencodeBridge" };
            thread.Start();

            EditorApplication.update += Pump;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;

            Debug.Log("[OpencodeBridge] listening on " + Port);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("[OpencodeBridge] start failed: " + exception.Message);
        }
    }

    static void Stop()
    {
        try
        {
            if (listener != null) listener.Stop();
        }
        catch { }
    }

    static void Loop()
    {
        while (listener != null && listener.IsListening)
        {
            HttpListenerContext context;
            try { context = listener.GetContext(); }
            catch { break; }

            try
            {
                string body;
                using (StreamReader reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                    body = reader.ReadToEnd();

                string response = ExecuteOnMainThread(body);

                byte[] bytes = Encoding.UTF8.GetBytes(response);
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                context.Response.Close();
            }
            catch (Exception exception)
            {
                try
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(
                        "{\"success\":false,\"error\":\"" + Escape(exception.Message) + "\"}");
                    context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    context.Response.Close();
                }
                catch { }
            }
        }
    }

    static string ExecuteOnMainThread(string code)
    {
        string output = null;
        Exception failure = null;
        ManualResetEvent done = new ManualResetEvent(false);

        lock (gate)
        {
            queue.Enqueue(() =>
            {
                try { output = Execute(code); }
                catch (Exception exception) { failure = exception; }
                finally { done.Set(); }
            });
        }

        if (!done.WaitOne(TimeSpan.FromSeconds(300)))
            return "{\"success\":false,\"error\":\"timeout waiting for editor main thread\"}";

        if (failure != null)
            return "{\"success\":false,\"error\":\"" + Escape(failure.ToString()) + "\"}";

        return "{\"success\":true,\"result\":\"" + Escape(output ?? string.Empty) + "\"}";
    }

    static void Pump()
    {
        while (true)
        {
            Action action;
            lock (gate)
            {
                if (queue.Count == 0) return;
                action = queue.Dequeue();
            }

            try { action(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }

    static string Execute(string code)
    {
        string source = @"
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

public static class __OpencodeRunner
{
    public static object Run()
    {
" + code + @"
    }
}
";

        CSharpCodeProvider provider = new CSharpCodeProvider();
        CompilerParameters parameters = new CompilerParameters();
        parameters.GenerateInMemory = true;
        parameters.GenerateExecutable = false;
        parameters.TreatWarningsAsErrors = false;

        HashSet<string> added = new HashSet<string>();
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Assembly assembly = assemblies[i];
            if (assembly == null || assembly.IsDynamic) continue;

            string location;
            try { location = assembly.Location; }
            catch { continue; }

            if (string.IsNullOrEmpty(location) || !File.Exists(location)) continue;

            // Satu assembly bisa muncul beberapa kali (load context berbeda).
            // Referensi ganda membuat CodeDom melihat tipe yang sama dua kali.
            string name;
            try { name = assembly.GetName().Name; }
            catch { continue; }

            if (string.IsNullOrEmpty(name)) continue;
            if (!added.Add(name)) continue;

            // CodeDom sudah membawa referensi BCL sendiri. Menambahkan
            // mscorlib/System.* lagi membuat tipe BCL terdefinisi dua kali.
            if (name == "mscorlib") continue;
            if (name == "System" || (name.StartsWith("System.") && name != "System.Core")) continue;
            if (name.StartsWith("Mono.") || name.StartsWith("Microsoft.")) continue;
            if (name.StartsWith("Windows.")) continue;

            parameters.ReferencedAssemblies.Add(location);
        }

        CompilerResults results = provider.CompileAssemblyFromSource(parameters, source);
        if (results.Errors != null && results.Errors.Count > 0)
        {
            StringBuilder errors = new StringBuilder();
            for (int i = 0; i < results.Errors.Count; i++)
            {
                CompilerError error = results.Errors[i];
                if (error.IsWarning) continue;
                if (errors.Length > 0) errors.Append(" | ");
                errors.Append("Line ").Append(error.Line).Append(": ").Append(error.ErrorText);
            }

            if (errors.Length > 0)
                throw new InvalidOperationException("Compilation failed: " + errors);
        }

        Type runner = results.CompiledAssembly.GetType("__OpencodeRunner");
        MethodInfo method = runner.GetMethod("Run");
        object value = method.Invoke(null, null);
        return value != null ? value.ToString() : string.Empty;
    }

    static string Escape(string value)
    {
        if (value == null) return string.Empty;

        StringBuilder builder = new StringBuilder(value.Length + 16);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '\\': builder.Append("\\\\"); break;
                case '"': builder.Append("\\\""); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (c < 32) builder.Append("\\u").Append(((int)c).ToString("x4"));
                    else builder.Append(c);
                    break;
            }
        }

        return builder.ToString();
    }
}
#endif
