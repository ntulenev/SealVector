namespace SealVector.Rules.Tests;

[Trait("Category", "Unit")]
public sealed class ParameterGuardTests
{
    [Theory]
    [InlineData("if (name is null) throw new Exception();", false)]
    [InlineData("if (!(name is not null)) return;", false)]
    [InlineData("if (name == null) return;", false)]
    [InlineData("if (name is \"\" or null) return;", false)]
    [InlineData("if (name is \"\" or \"City\") return;", true)]
    [InlineData("if (name is [] or null) return;", false)]
    [InlineData("if (name is null or []) return;", false)]
    [InlineData("if (name is [] or [_]) return;", true)]
    [InlineData("if (name is \"\" or [_]) return;", true)]
    [InlineData("if (name is [_] or \"\") return;", true)]
    [InlineData("if (name == other) return;", true)]
    [InlineData("if (string.Equals(name, other)) return;", true)]
    [InlineData("if (other is null) return;", true)]
    [InlineData("if (false) File.Delete(name); ArgumentNullException.ThrowIfNull(name);", false)]
    [InlineData("_ = other ?? throw new Exception();", true)]
    [InlineData("_ = File.Exists(name); ArgumentNullException.ThrowIfNull(name);", false)]
    [InlineData("_ = Directory.Exists(name); ArgumentNullException.ThrowIfNull(name);", false)]
    [InlineData("new FileInfo(name).Refresh(); ArgumentNullException.ThrowIfNull(name);", false)]
    [InlineData("if (string.IsNullOrEmpty(name)) return;", false)]
    [InlineData("if (string.IsNullOrWhiteSpace(name)) return;", false)]
    [InlineData("if (string.IsNullOrEmpty(other)) return;", true)]
    [InlineData("if (name is null or \"\") return;", false)]
    [InlineData("if (name is not null and not \"\") return;", true)]
    [InlineData("if (name is { Length: > 0 }) return;", true)]
    [InlineData("if (null == name) return;", false)]
    [InlineData("if (object.ReferenceEquals(name, null)) return;", true)]
    [InlineData("if (!flag) return;", true)]
    [InlineData("if (null != name) { _ = name.Length; } return;", false)]
    [InlineData("if (name != null) return;", true)]
    [InlineData("if (name is { }) { _ = name.Length; } return;", false)]
    [InlineData("if (name is string team) { _ = name.Length; } return;", false)]
    [InlineData("if (name is \"Leeds\") return;", true)]
    [InlineData("if (name is [_, ..]) return;", true)]
    [InlineData("if (name is not [_, ..]) return;", true)]
    [InlineData("if (name.Length > 0) return;", true)]
    [InlineData("if (name is null || name.Length == 0) return;", false)]
    [InlineData("if (other == name) return;", true)]
    [InlineData("var copy = name; ArgumentNullException.ThrowIfNull(copy);", false)]
    [InlineData("var copy = name; copy = other; ArgumentNullException.ThrowIfNull(copy);", true)]
    [InlineData("var copy = (object)name; name = \"Town\"; _ = copy.ToString();", true)]
    [InlineData("name = other; ArgumentNullException.ThrowIfNull(other);", false)]
    [InlineData("ArgumentException.ThrowIfNullOrEmpty(name);", false)]
    [InlineData("ArgumentException.ThrowIfNullOrWhiteSpace(name);", false)]
    [InlineData("var x = name ?? throw new Exception();", false)]
    [InlineData("try { ArgumentNullException.ThrowIfNull(name); } catch { _ = name.Trim(); }", true)]
    [InlineData("do { if (other.Length == 0) break; } while (flag);", true)]
    [InlineData("foreach (var value in other) ArgumentNullException.ThrowIfNull(name);", true)]
    [InlineData("ArgumentNullException.ThrowIfNull(nameof(name));", true)]
    [InlineData("ArgumentNullException.ThrowIfNull(name.Trim());", true)]
    [InlineData("_ = name.Any();", true)]
    public Task AllPathsMustValidateTheSameInputAsync(string statement, bool unsafePath) =>
        AnalyzerTests.CheckAsync("SV012", unsafePath, $$"""
            internal class Team
            {
                public void Read(string name, bool flag = false, string other = "club")
                {
                    {{statement}}
                    _ = name.Length;
                }
            }
            """);

    [Theory]
    [InlineData("var task = Task.FromResult(name); return task;", true)]
    [InlineData("var task = ValueTask.FromResult(name); return task;", true)]
    [InlineData("return (object)name;", true)]
    [InlineData("return Task.FromResult(name);", true)]
    [InlineData("return Task.FromResult(\"City\");", false)]
    [InlineData("var value = Path.GetFileName(name); return value;", true)]
    [InlineData("return name[0];", true)]
    [InlineData("return name.ToCharArray()[0];", true)]
    [InlineData("return name ?? \"City\";", false)]
    [InlineData("return false;", false)]
    public Task UncheckedInputsCannotEscapeThroughResultsAsync(string body, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, "class Team { public object Label(string name) { " + body + " } }");

    [Theory]
    [InlineData("File.ReadAllText(name)")]
    [InlineData("File.WriteAllText(name, name)")]
    [InlineData("File.AppendAllText(name, name)")]
    [InlineData("File.OpenRead(name)")]
    [InlineData("File.Create(name)")]
    [InlineData("File.Delete(name)")]
    [InlineData("File.Move(name, name)")]
    [InlineData("File.Copy(name, name)")]
    [InlineData("File.Replace(name, name, null)")]
    [InlineData("new DirectoryInfo(name).Create()")]
    [InlineData("((FileSystemInfo)new FileInfo(name)).Delete()")]
    [InlineData("Directory.CreateDirectory(name)")]
    [InlineData("new FileInfo(name).Delete()")]
    [InlineData("new StreamWriter(name)")]
    [InlineData("new StreamReader(name)")]
    [InlineData("new FileStream(name, FileMode.Open)")]
    public Task NoFileWorkBeforeValidationAsync(string operation) =>
        AnalyzerTests.CheckAsync("SV012", true, "class Team { public void Read(string name) { " + operation + "; } }");

    [Theory]
    [InlineData("class Team(string name) { string Label { get; } = name; }", true)]
    [InlineData("class Team(string name) { string Label { get; } = name ?? throw new Exception(); }", false)]
    [InlineData("class Team(string name) { string Label() => nameof(name); }", false)]
    [InlineData("class Team(string name) : Exception(name);", false)]
    [InlineData("class Team(IDisposable value) { IDisposable V = value ?? throw new Exception(); }", false)]
    [InlineData("class Team(IDisposable value) { IDisposable V = value; }", true)]
    [InlineData("class Team { string Label; public Team(string name) { Label = name; } }", true)]
    [InlineData("class Team { public Team(string name) : this(name, true) {} Team(string n, bool b) {} }", false)]
    public Task ConstructorInputsMustBeGuardedOrForwardedAsync(string source, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, source);

    [Theory]
    [InlineData("ArgumentNullException.ThrowIfNull(text);", false)]
    [InlineData("", true)]
    public Task ConstructorHelperMustGuardTheForwardedInputAsync(string guard, bool invalid) =>
        AnalyzerTests.CheckAsync("SV012", invalid, $$"""
            class Team : Exception
            {
                public Team(string name) : base(Check(name)) { _ = name.Length; }
                private static string Check(string text) { {{guard}} return text; }
            }
            """);
}
