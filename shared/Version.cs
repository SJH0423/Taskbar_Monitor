// 두 프로그램의 버전 (파일 속성에 나온다) — 올릴 때는 app.manifest 두 개의 assemblyIdentity 도 함께 고친다
using System.Reflection;

[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]
