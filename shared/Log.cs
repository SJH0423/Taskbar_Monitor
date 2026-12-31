// 시작 · 붙임 · 오류만 적는 기록 (실행 파일 옆, 실행 파일과 같은 이름의 .log)
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

static class Log
{
    static readonly string File = Path.ChangeExtension(Assembly.GetEntryAssembly().Location, ".log");
    static readonly HashSet<string> seen = new HashSet<string>();
    static readonly object gate = new object();

    public static void Write(string text)
    {
        lock (gate)
        {
            try { System.IO.File.AppendAllText(File, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + Environment.NewLine, Encoding.UTF8); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // 같은 오류가 매초 쌓이지 않게 한 번만 적는다
    public static void Once(string where, Exception e)
    {
        lock (gate) { if (!seen.Add(where + e.GetType().Name + e.Message)) return; }
        Write(where + ": " + e);
    }
}
