using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdExplorer.Features.Services.CodeGraph;
using MdExplorer.Features.Services.CodeGraph.Clang;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MdExplorer.Features.Tests.CodeGraph
{
    /// <summary>
    /// Sprint 2026-12-03-Grafo-Del-Codice-C-Cpp, F2: C e C++ con Clang. Il compilatore non è nel repository: i test lo
    /// prendono dalla cartella indicata da <c>MDE_CLANG_HOME</c> (librerie + <c>include/</c>) e senza restano inconclusivi.
    /// Sorgenti inventati: una gerarchia con un metodo virtuale, un template, una macro che contiene una chiamata, un
    /// modulo C con una callback, un'intestazione condivisa fra C e C++.
    /// </summary>
    [TestClass]
    public class ClangCppExtractorShould
    {
        private string _root, _project;
        private ClangToolchainStore _store;

        [TestInitialize]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), "mde-cpp-tests", Guid.NewGuid().ToString("N"));
            _project = Path.Combine(_root, "project");
            Directory.CreateDirectory(Path.Combine(_project, "src", "geo"));
            Directory.CreateDirectory(Path.Combine(_project, "src", "c"));
            _store = new ClangToolchainStore(Path.Combine(_root, "appdata"));
            if (!_store.IsInstalled) Assert.Inconclusive($"compilatore C/C++ non disponibile ({_store.Missing()}): indicare la cartella con {ClangToolchain.HomeVariable}");

            Write("src/geo/shape.h",
                "#pragma once\n#include <vector>\n#include \"../c/log.h\"\n\nnamespace geo {\n\n" +
                "// Una figura piana.\nclass Shape {\npublic:\n    virtual ~Shape() = default;\n    virtual double area() const = 0;\n    const char* name() const { return name_; }\nprotected:\n    const char* name_ = \"shape\";\n};\n\n" +
                "class Circle : public Shape {\npublic:\n    explicit Circle(double r, int segments = 16 * 2);\n    double area() const override;\nprivate:\n    double r_;\n};\n\n" +
                "struct Point { double x; double y; };\n\nenum class Unit { Meter, Foot };\n\ntypedef std::vector<Shape*> Shapes;\n\n" +
                "double total(const Shapes& shapes, double* largest);\n\ntemplate <typename T> T twice(T v) { return v + v; }\n\n}\n");
            Write("src/geo/shape.cpp",
                "#include \"shape.h\"\n\n#define TRACE(x) log_line(x)\n\nnamespace geo {\n\n" +
                "Circle::Circle(double r, int segments) : r_(r) { (void)segments; }\n\n" +
                "double Circle::area() const {\n    return 3.14159 * r_ * r_;\n}\n\n" +
                "double total(const Shapes& shapes, double* largest) {\n    double sum = 0;\n    for (Shape* s : shapes) {\n        sum += s->area();\n    }\n    TRACE(\"total\");\n    if (largest) *largest = twice(sum);\n    return sum;\n}\n\n}\n");
            Write("src/geo/main.cpp",
                "#include \"shape.h\"\n#include \"missing.h\"\n\nstatic int helper(int v) { return v + 1; }\n\n" +
                "int main() {\n    geo::Circle c(1.0);\n    geo::Shapes all;\n    all.push_back(&c);\n    geo::Point p{1, 2};\n    double big = 0;\n    log_each(3, helper);\n    return (int)geo::total(all, &big) + helper((int)p.x);\n}\n");
            Write("src/c/log.h",
                "#ifndef LOG_H\n#define LOG_H\n#ifdef __cplusplus\nextern \"C\" {\n#endif\n\ntypedef int (*visit_fn)(int);\n\ntypedef struct {\n    int lines;\n} log_state;\n\nenum { LOG_QUIET, LOG_LOUD };\n\n" +
                "/* Scrive una riga. */\nvoid log_line(const char* text);\nint log_each(int n, visit_fn visit);\n\n#ifdef __cplusplus\n}\n#endif\n#endif\n");
            Write("src/c/log.c",
                "#include <stdio.h>\n#include \"log.h\"\n\nstatic log_state state;\n\nvoid log_line(const char* text) {\n    state.lines++;\n    printf(\"%s\\n\", text);\n}\n\n" +
                "int log_each(int n, visit_fn visit) {\n    int sum = 0;\n    for (int i = 0; i < n; i++) sum += visit(i);\n    return sum;\n}\n");
            Write("src/c/alone.h", "struct sqlite3;\nint open_db(struct sqlite3* db);\n");
        }

        [TestCleanup]
        public void Cleanup() { try { Directory.Delete(_root, true); } catch { } }

        private void Write(string relative, string text) => File.WriteAllText(Path.Combine(_project, relative.Replace('/', Path.DirectorySeparatorChar)), text);

        private CodeExtractionRequest Request(Func<string, bool> emit = null)
        {
            var files = Directory.GetFiles(Path.Combine(_project, "src"), "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new CodeSourceFile(f, CodeGraphPaths.ToProjectRelative(_project, f))).ToList();
            return new CodeExtractionRequest { ProjectPath = _project, AllFiles = files, FilesToEmit = emit == null ? files : files.Where(f => emit(f.LogicalPath)).ToList() };
        }

        private ClangCppExtractor Extractor() => new(_store, NullLogger<ClangCppExtractor>.Instance);

        private static ScriptSymbol Symbol(CodeScript s, string qualified) => s.Symbols.SingleOrDefault(x => x.QualifiedName == qualified)
            ?? throw new AssertFailedException($"'{qualified}' non c'è in {s.Header.Source}: {string.Join(", ", s.Symbols.Select(x => x.Kind + " " + x.QualifiedName))}");

        private static bool Has(CodeScript s, string from, string relation, string to, string confidence = null)
        {
            var a = Symbol(s, from).Id; var b = Symbol(s, to).Id;
            return s.Edges.Any(e => e.SourceId == a && e.TargetId == b && e.Relation == relation && (confidence == null || e.Confidence == confidence));
        }

        private static CodeScript Of(CodeExtractionResult r, string path) => r.Scripts.Single(s => s.File.LogicalPath == path).Script;

        /// <summary>Una relazione fra due simboli che possono stare in file diversi: gli id sono chiavi, uguali in ogni file.</summary>
        private static bool Has(CodeExtractionResult r, string inFile, string from, string relation, string to, string confidence = null, int? line = null)
        {
            string IdOf(string qualified) => r.Scripts.SelectMany(s => s.Script.Symbols).First(x => x.QualifiedName == qualified).Id;
            var a = IdOf(from); var b = IdOf(to);
            return Of(r, inFile).Edges.Any(e => e.SourceId == a && e.TargetId == b && e.Relation == relation && (confidence == null || e.Confidence == confidence) && (line == null || e.Line == line));
        }

        [TestMethod]
        public void Extract_types_members_signatures_and_parameters_with_declaration_and_definition_as_one_symbol()
        {
            var x = Extractor();
            Assert.AreEqual("ready", x.Availability);
            var r = x.Extract(Request());
            Assert.AreEqual(6, r.Scripts.Count);
            var h = Of(r, "src/geo/shape.h"); var cpp = Of(r, "src/geo/shape.cpp");

            var shape = Symbol(h, "geo::Shape");
            Assert.AreEqual("class", shape.Kind);
            Assert.AreEqual("// Una figura piana.", shape.Comment);
            Assert.AreEqual((8, 15), (shape.LineStart, shape.LineEnd));
            Assert.AreEqual("struct", Symbol(h, "geo::Point").Kind);
            Assert.AreEqual("enum", Symbol(h, "geo::Unit").Kind);
            Assert.AreEqual(Symbol(h, "geo::Unit").Id, Symbol(h, "geo::Unit::Meter").ParentId);
            Assert.AreEqual("protected", Symbol(h, "geo::Shape::name_").Visibility);
            Assert.AreEqual("private", Symbol(h, "geo::Circle::r_").Visibility);
            Assert.AreEqual("typedef std::vector<Shape *> geo::Shapes", Symbol(h, "geo::Shapes").Signature);
            Assert.AreEqual("double geo::Shape::area() const", Symbol(h, "geo::Shape::area()").Signature);
            Assert.AreEqual("function", Symbol(h, "geo::twice(T)").Kind);

            // dichiarata nell'intestazione, definita nel .cpp: un simbolo solo, nel file della definizione, con il suo corpo
            Assert.IsFalse(h.Symbols.Any(s => s.Name == "total" || s.QualifiedName.StartsWith("geo::Circle::Circle") || s.QualifiedName == "geo::Circle::area()"));
            var total = Symbol(cpp, "geo::total(const Shapes &, double *)");
            Assert.AreEqual((13, 21), (total.LineStart, total.LineEnd));
            Assert.AreEqual("double", total.ReturnType);
            var area = Symbol(cpp, "geo::Circle::area()");
            Assert.AreEqual("method", area.Kind);
            Assert.AreEqual(Symbol(h, "geo::Circle").Id, area.ParentId, "il metodo definito fuori dalla classe è della classe");
            var ctor = Symbol(cpp, "geo::Circle::Circle(double, int)");
            Assert.AreEqual("constructor", ctor.Kind);
            Assert.IsNull(ctor.ReturnType);

            var ps = cpp.Parameters.Where(p => p.SymbolId == total.Id).OrderBy(p => p.Position).ToList();
            Assert.AreEqual("shapes:const Shapes &:in|largest:double *:ref", string.Join("|", ps.Select(p => $"{p.Name}:{p.ParameterType}:{p.Direction}")));
            Assert.IsTrue(ps[1].IsNullable);
            // il valore predefinito è scritto solo nell'intestazione: resta del simbolo
            Assert.AreEqual("16*2", cpp.Parameters.Single(p => p.SymbolId == ctor.Id && p.Name == "segments").DefaultValue);

            // ogni riga di una relazione è una riga del SUO file (ciò che viene dalla dichiarazione vale alla riga del simbolo)
            foreach (var (file, script) in r.Scripts)
            {
                var lines = File.ReadAllText(file.AbsolutePath).Count(ch => ch == '\n');
                Assert.IsFalse(script.Edges.Any(e => e.Line > lines), $"{file.LogicalPath}: una relazione oltre l'ultima riga");
            }
        }

        [TestMethod]
        public void Resolve_inheritance_virtual_calls_templates_macros_and_callbacks()
        {
            var r = Extractor().Extract(Request());
            Assert.IsTrue(Has(r, "src/geo/shape.h", "geo::Circle", "inherits", "geo::Shape", "extracted"));
            const string total = "geo::total(const Shapes &, double *)";
            // s->area() su un puntatore alla base: il metodo nominato è certo, la ridefinizione che può girare è dedotta
            Assert.IsTrue(Has(r, "src/geo/shape.cpp", total, "calls", "geo::Shape::area()", "extracted", 16));
            Assert.IsTrue(Has(r, "src/geo/shape.cpp", total, "calls", "geo::Circle::area()", "inferred", 16));
            // la chiamata dentro la macro TRACE, alla riga dove la macro è usata
            Assert.IsTrue(Has(r, "src/geo/shape.cpp", total, "calls", "log_line(const char *)", "extracted", 18));
            // twice<double> è twice
            Assert.IsTrue(Has(r, "src/geo/shape.cpp", total, "calls", "geo::twice(T)", "extracted", 19));
            Assert.IsTrue(Has(r, "src/geo/shape.cpp", total, "references", "geo::Shapes"));

            const string main = "main()";
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "instantiates", "geo::Circle", "extracted", 7));
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "calls", "geo::Circle::Circle(double, int)", "extracted", 7));
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "calls", total, "extracted", 13));
            // C chiamato dal C++ senza ponti (extern "C"): stessa chiave nelle due lingue
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "calls", "log_each(int, visit_fn)", "extracted", 12));
            // helper passata come valore: chi la riceve può eseguirla (dedotto); chiamata direttamente: certo
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "calls", "helper(int)", "inferred", 12));
            Assert.IsTrue(Has(r, "src/geo/main.cpp", main, "calls", "helper(int)", "extracted", 13));
            Assert.AreEqual("internal", Symbol(Of(r, "src/geo/main.cpp"), "helper(int)").Visibility);

            // fuori dall'ambito: simboli esterni col loro nome, mai una destinazione inventata
            var m = Of(r, "src/geo/main.cpp");
            Assert.AreEqual("external", Symbol(m, "std::vector::push_back").Kind);
            Assert.AreEqual("external", Symbol(Of(r, "src/c/log.c"), "printf").Kind);
            Assert.AreEqual("external", Symbol(Of(r, "src/c/alone.h"), "sqlite3").Kind, "una struct solo annunciata è esterna");

            // nessuna relazione verso un nodo che nessun file dichiara
            var declared = new HashSet<string>(r.Scripts.SelectMany(s => s.Script.Symbols).Select(s => s.Id));
            foreach (var (file, script) in r.Scripts)
                Assert.IsFalse(script.Edges.Any(e => !declared.Contains(e.TargetId) || !declared.Contains(e.SourceId)), $"{file.LogicalPath}: una relazione verso un nodo che non esiste");
        }

        [TestMethod]
        public void Treat_c_and_cpp_as_one_language_with_files_as_modules_and_includes()
        {
            var r = Extractor().Extract(Request());
            var logH = Of(r, "src/c/log.h"); var logC = Of(r, "src/c/log.c");
            Assert.AreEqual("src/c/log.h (C, C++)", Symbol(logH, "src/c/log.h").Signature, "D1: resta scritto come è stato compilato");
            Assert.AreEqual("src/c/log.c (C)", Symbol(logC, "src/c/log.c").Signature);
            Assert.AreEqual("module", Symbol(logC, "src/c/log.c").Kind);
            Assert.IsTrue(r.Scripts.All(s => s.Script.Header.Language == CodeLanguages.Cpp && s.Script.Header.Extractor == "clang"));

            // typedef struct {…} log_state; è la struct, non due nodi; l'enum senza nome dà le costanti al file
            Assert.AreEqual("struct", logH.Symbols.Single(s => s.Name == "log_state").Kind);
            Assert.AreEqual(Symbol(logH, "src/c/log.h").Id, Symbol(logH, "LOG_QUIET").ParentId);
            Assert.AreEqual("typedef int (*)(int) visit_fn", Symbol(logH, "visit_fn").Signature);
            Assert.AreEqual("in", logC.Parameters.Single(p => p.Name == "visit").Direction, "una callback non è un parametro di uscita");
            Assert.AreEqual("/* Scrive una riga. */", Symbol(logC, "log_line(const char *)").Comment);
            Assert.IsTrue(Symbol(logC, "state").IsStatic);
            Assert.IsTrue(Has(r, "src/c/log.c", "state", "references", "log_state"));

            Assert.IsTrue(Has(r, "src/c/log.c", "src/c/log.c", "imports", "src/c/log.h", "extracted", 2));
            Assert.IsTrue(Has(r, "src/geo/shape.h", "src/geo/shape.h", "imports", "src/c/log.h", "extracted", 3));
            Assert.IsTrue(Has(r, "src/c/log.c", "src/c/log.c", "imports", "<stdio.h>"));

            // un #include che non si trova: detto negli avvisi, e l'analisi prosegue
            Assert.IsTrue(Has(r, "src/geo/main.cpp", "src/geo/main.cpp", "imports", "<missing.h>", "ambiguous", 2));
            Assert.AreEqual(3, r.Warnings.Count, string.Join(" | ", r.Warnings));
            Assert.AreEqual(CodeWarnings.Unresolved, r.Warnings.KindAt(0));
            StringAssert.Contains(r.Warnings[0], "src/geo/main.cpp:2 <missing.h>");
            Assert.AreEqual(CodeWarnings.LanguageRules, r.Warnings.KindAt(1));
            // D4: senza file di progetto si analizza lo stesso, e si dice con quali opzioni
            Assert.AreEqual(CodeWarnings.OptionsAssumed, r.Warnings.KindAt(2));
            StringAssert.Contains(r.Warnings[2], "3 sources out of 3");
            StringAssert.Contains(r.Warnings[2], "no compile_commands.json");
        }

        [TestMethod]
        public void Give_the_same_scripts_on_every_run_and_when_only_some_files_are_written()
        {
            static string Flat(CodeScript s) => string.Join("\n",
                s.Symbols.Select(x => $"S {x.Id} {x.Kind} {x.QualifiedName} {x.LineStart}-{x.LineEnd} {x.Signature} {x.ParentId} {x.Visibility}")
                .Concat(s.Parameters.Select(p => $"P {p.SymbolId} {p.Position} {p.Name} {p.ParameterType} {p.Direction} {p.DefaultValue}"))
                .Concat(s.Edges.Select(e => $"E {e.SourceId} {e.TargetId} {e.Relation} {e.Confidence} {e.Line}")));

            var first = Extractor().Extract(Request());
            var second = Extractor().Extract(Request());
            foreach (var (file, script) in first.Scripts)
                Assert.AreEqual(Flat(script), Flat(Of(second, file.LogicalPath)), file.LogicalPath);

            // si riscrive solo l'intestazione: stesso contenuto, perché le unità si analizzano comunque tutte
            var only = Extractor().Extract(Request(p => p == "src/geo/shape.h"));
            Assert.AreEqual(1, only.Scripts.Count);
            Assert.AreEqual(Flat(Of(first, "src/geo/shape.h")), Flat(only.Scripts[0].Script));
        }

        [TestMethod]
        public void Refuse_to_work_without_the_compiler_saying_what_is_missing()
        {
            var empty = new ClangToolchainStore(Path.Combine(_root, "vuoto"), () => null);
            var x = new ClangCppExtractor(empty, NullLogger<ClangCppExtractor>.Instance);
            StringAssert.Contains(x.Availability, "C/C++");
            Assert.AreNotEqual("ready", x.Availability);
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => x.Extract(Request()));
            StringAssert.Contains(ex.Message, "C/C++");
        }

        [TestMethod]
        public void Go_through_the_rest_of_the_analysis_ids_per_file_body_hashes_and_the_graph_file()
        {
            var r = Extractor().Extract(Request());
            // come CodeAnalysisService: id per file, poi gli hash del corpo dal testo, poi il file del grafo
            var declarations = new CodeDeclarations();
            foreach (var (file, script) in r.Scripts) declarations.Add(file.LogicalPath, script);
            Assert.AreEqual(0, declarations.Shared.Count, "nessun simbolo dichiarato in due file: " + string.Join(", ", declarations.Shared.Select(x => x.Key)));
            foreach (var (file, script) in r.Scripts)
            {
                Assert.AreEqual(0, CodeFileScope.Apply(script, declarations), $"{file.LogicalPath}: destinazioni che nessun file dichiara");
                CodeBodyHash.Apply(script, File.ReadAllText(file.AbsolutePath));
                var again = CodeScriptParser.Parse(CodeScriptWriter.Serialize(script), file.LogicalPath);
                Assert.AreEqual(script.Symbols.Count, again.Symbols.Count, file.LogicalPath);
                Assert.AreEqual(script.Edges.Count, again.Edges.Count, file.LogicalPath);
                Assert.AreEqual(script.Parameters.Count, again.Parameters.Count, file.LogicalPath);
            }
            var cpp = Of(r, "src/geo/shape.cpp");
            Assert.IsNotNull(cpp.Symbols.Single(s => s.Name == "total").BodyHash, "una funzione con corpo ha il suo hash");
            // dopo gli id per file la chiamata fra file arriva ancora al simbolo giusto
            var total = cpp.Symbols.Single(s => s.Name == "total").Id;
            var main = Of(r, "src/geo/main.cpp");
            Assert.IsTrue(main.Edges.Any(e => e.TargetId == total && e.Relation == "calls"));
        }

        [TestMethod]
        public void Take_each_source_options_from_compile_commands_and_say_which_sources_have_none()
        {
            // una libreria fuori dall'ambito e un sorgente che esiste davvero solo con la macro del progetto
            Directory.CreateDirectory(Path.Combine(_root, "sdk"));
            File.WriteAllText(Path.Combine(_root, "sdk", "sdk.h"), "int sdk_value(void);\n");
            Write("src/c/feature.c", "#include <sdk.h>\n\n#ifdef WITH_EXTRA\nint extra(void) { return sdk_value() + WITH_EXTRA; }\n#endif\n");
            Directory.CreateDirectory(Path.Combine(_project, "build"));

            var without = Extractor().Extract(Request());
            Assert.IsFalse(Of(without, "src/c/feature.c").Symbols.Any(s => s.Name == "extra"), "senza le opzioni del progetto la macro non c'è");
            StringAssert.Contains(without.Warnings[0], "src/c/feature.c:1 <sdk.h>");

            // una voce con «command» (percorsi relativi alla cartella della voce), una con «arguments»
            var build = Path.Combine(_project, "build");
            var json = "[\n" +
                " { \"directory\": " + System.Text.Json.JsonSerializer.Serialize(build) + ", \"file\": \"../src/c/feature.c\",\n" +
                "   \"command\": \"cc -O2 -Wall -DWITH_EXTRA=1 -isystem ../../sdk -c ../src/c/feature.c -o feature.o\" },\n" +
                " { \"directory\": " + System.Text.Json.JsonSerializer.Serialize(build) + ", \"file\": " + System.Text.Json.JsonSerializer.Serialize(Path.Combine(_project, "src", "c", "log.c")) + ",\n" +
                "   \"arguments\": [\"cc\", \"-std=c11\", \"-I\", \"../src/c\", \"-c\", \"log.c\"] }\n]\n";
            File.WriteAllText(Path.Combine(build, "compile_commands.json"), json);

            var r = Extractor().Extract(Request());
            var feature = Of(r, "src/c/feature.c");
            var extra = Symbol(feature, "extra()");
            Assert.AreEqual("function", extra.Kind);
            Assert.AreEqual("external", Symbol(feature, "sdk_value").Kind, "la libreria è fuori dall'ambito: esterna, ma trovata");
            Assert.IsTrue(feature.Edges.Any(e => e.SourceId == extra.Id && e.Relation == "calls" && e.TargetId == Symbol(feature, "sdk_value").Id));
            Assert.IsFalse(r.Warnings.Any(w => w.Contains("<sdk.h>")), string.Join(" | ", r.Warnings));
            Assert.IsTrue(Of(r, "src/c/log.c").Symbols.Any(s => s.Name == "log_line"));

            var i = Enumerable.Range(0, r.Warnings.Count).Single(k => r.Warnings.KindAt(k) == CodeWarnings.OptionsAssumed);
            StringAssert.Contains(r.Warnings[i], "2 sources out of 4");
            StringAssert.Contains(r.Warnings[i], "not named in build/compile_commands.json");
            StringAssert.Contains(r.Warnings[i], "src/geo/main.cpp; src/geo/shape.cpp");
            Assert.IsFalse(r.Warnings.Any(w => w.Contains("system headers")), "le intestazioni di sistema di questa macchina ci sono");

            // un file di progetto rotto si dice, e i sorgenti tornano alle opzioni predefinite
            File.WriteAllText(Path.Combine(build, "compile_commands.json"), "{ non è json");
            var broken = Extractor().Extract(Request());
            Assert.IsTrue(Enumerable.Range(0, broken.Warnings.Count).Any(k => broken.Warnings.KindAt(k) == CodeWarnings.FileUnreadable && broken.Warnings[k].Contains("compile_commands.json")));
            Assert.IsTrue(broken.Warnings.Any(w => w.Contains("4 sources out of 4")));
        }

        [TestMethod]
        public void Keep_apart_a_name_defined_in_several_files_because_they_are_different_programs()
        {
            // due programmi nello stesso ambito: ognuno il suo main e la sua run(), dichiarata in un'intestazione comune
            Directory.CreateDirectory(Path.Combine(_project, "src", "two"));
            Write("src/two/run.h", "int run(int n);\n");
            Write("src/two/a.c", "#include \"run.h\"\n\nint run(int n) { return n + 1; }\n\nint main(void) { return run(1); }\n");
            Write("src/two/b.c", "#include \"run.h\"\n\nint run(int n) { return n + 2; }\n\nint main(void) { return run(2); }\n");
            Write("src/two/user.c", "#include \"run.h\"\n\nint use(void) { return run(3); }\n");

            var r = Extractor().Extract(Request());
            var a = Of(r, "src/two/a.c"); var b = Of(r, "src/two/b.c"); var user = Of(r, "src/two/user.c");
            ScriptSymbol In(CodeScript script, string name) => script.Symbols.Single(s => s.Name == name && s.Kind == "function");

            Assert.AreNotEqual(In(a, "main").Id, In(b, "main").Id, "due main = due simboli");
            Assert.AreNotEqual(In(a, "run").Id, In(b, "run").Id);
            // ogni id è scritto da un file solo: nessun nodo con due percorsi e due firme
            var writers = r.Scripts.SelectMany(x => x.Script.Symbols.Where(s => s.Kind is "function").Select(s => (s.Id, x.File.LogicalPath))).GroupBy(x => x.Id).Where(g => g.Count() > 1).ToList();
            Assert.AreEqual(0, writers.Count, string.Join(" | ", writers.Select(g => string.Join(",", g.Select(x => x.LogicalPath)))));

            // chi vede la definizione nella sua unità la chiama con certezza…
            var callA = a.Edges.Single(e => e.SourceId == In(a, "main").Id && e.Relation == "calls");
            Assert.AreEqual(In(a, "run").Id, callA.TargetId);
            Assert.AreEqual("extracted", callA.Confidence);
            Assert.AreEqual(In(b, "run").Id, b.Edges.Single(e => e.SourceId == In(b, "main").Id && e.Relation == "calls").TargetId);
            // …chi vede solo la dichiarazione non sa quale programma lo collegherà: tutte e due, incerte
            var calls = user.Edges.Where(e => e.SourceId == In(user, "use").Id && e.Relation == "calls").ToList();
            CollectionAssert.AreEquivalent(new[] { In(a, "run").Id, In(b, "run").Id }, calls.Select(e => e.TargetId).ToList());
            Assert.IsTrue(calls.All(e => e.Confidence == "ambiguous"));
            // la dichiarazione nell'intestazione non è un terzo simbolo
            Assert.IsFalse(Of(r, "src/two/run.h").Symbols.Any(s => s.Name == "run" && s.Kind == "function"));
        }

        [TestMethod]
        public void Link_the_sql_written_in_strings_and_mark_the_trivial_methods()
        {
            Directory.CreateDirectory(Path.Combine(_project, "src", "db"));
            Write("src/db/store.cpp",
                "#include <cstdio>\n\n" +
                "enum Mode { Fast, Slow };\n\n" +
                "class Store {\n public:\n" +
                "  int count() const { return count_; }\n" +
                "  void setCount(int value) { this->count_ = value; }\n" +
                "  Mode mode() const { return Fast; }\n" +
                "  const char* name() const { return \"store\"; }\n" +
                "  void reset() {}\n" +
                "  int twice() const { return count() * 2; }\n" +
                "  void load(char* buffer, const char* table);\n" +
                " private:\n  int count_ = 0;\n};\n\n" +
                "void Store::load(char* buffer, const char* table) {\n" +
                "  const char* q = \"SELECT id, name FROM customers \"\n                  \"WHERE active = 1\";\n" +
                "  std::snprintf(buffer, 100, \"UPDATE orders SET total = %d WHERE id = %ld\", 1, 2L);\n" +
                "  std::snprintf(buffer, 100, \"DELETE FROM %s WHERE id = 3\", table);\n" +
                "  std::puts(\"loading the store, please wait\");\n  (void)q;\n}\n");

            var r = Extractor().Extract(Request());
            var store = Of(r, "src/db/store.cpp");
            (string, string) Shape(string qualified) { var m = Symbol(store, qualified); return (m.Trivial, m.TrivialOf); }
            Assert.AreEqual(("getter", "count_"), Shape("Store::count()"));
            Assert.AreEqual(("setter", "count_"), Shape("Store::setCount(int)"));
            Assert.AreEqual(("constant", "Fast"), Shape("Store::mode()"));
            Assert.AreEqual(("constant", "\"store\""), Shape("Store::name()"));
            Assert.AreEqual(("empty", null), Shape("Store::reset()"));
            Assert.AreEqual((null, null), Shape("Store::twice()"), "un delegante non è banale");

            var load = Symbol(store, "Store::load(char *, const char *)");
            Assert.IsNull(load.Trivial);
            var sql = store.Edges.Where(e => e.SourceId == load.Id && store.Symbols.Any(x => x.Id == e.TargetId && x.Language == "sql"))
                .Select(e => $"{e.Relation} {store.Symbols.Single(x => x.Id == e.TargetId).QualifiedName} {e.Confidence} {e.Line}").OrderBy(x => x, StringComparer.Ordinal).ToList();
            Assert.AreEqual("reads customers inferred 19 | writes ? ambiguous 22 | writes orders inferred 21", string.Join(" | ", sql));
        }

        [TestMethod]
        public void Read_visual_cpp_projects_for_the_options_and_the_project_of_each_file()
        {
            string Vcx(string body) => "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<Project DefaultTargets=\"Build\" xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\n" +
                "  <ItemGroup Label=\"ProjectConfigurations\">\n" +
                "    <ProjectConfiguration Include=\"Debug|Win32\"><Configuration>Debug</Configuration><Platform>Win32</Platform></ProjectConfiguration>\n" +
                "    <ProjectConfiguration Include=\"Debug|x64\"><Configuration>Debug</Configuration><Platform>x64</Platform></ProjectConfiguration>\n" +
                "    <ProjectConfiguration Include=\"Release|x64\"><Configuration>Release</Configuration><Platform>x64</Platform></ProjectConfiguration>\n" +
                "  </ItemGroup>\n" +
                "  <Import Project=\"$(VCTargetsPath)\\Microsoft.Cpp.Default.props\" />\n" + body + "</Project>\n";
            foreach (var d in new[] { "vs/app", "vs/lib/include", "vs/lib/src", "vs/props" }) Directory.CreateDirectory(Path.Combine(_project, "src", d));
            Write("src/vs/props/common.props", "<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\n  <PropertyGroup><LibRoot>$(MSBuildThisFileDirectory)..\\lib\\</LibRoot></PropertyGroup>\n" +
                "  <ItemDefinitionGroup><ClCompile><PreprocessorDefinitions>FROM_SHEET;%(PreprocessorDefinitions)</PreprocessorDefinitions></ClCompile></ItemDefinitionGroup>\n</Project>\n");
            Write("src/vs/lib/include/lib.h", "#ifdef LIB_FAST\nint lib_fast(void);\n#endif\nint lib_slow(void);\n");
            Write("src/vs/lib/src/lib.c", "#include \"lib.h\"\n#ifdef LIB_FAST\nint lib_fast(void) { return 1; }\n#endif\nint lib_slow(void) { return 2; }\n");
            Write("src/vs/lib/src/old.c", "int old_code(void) { return 0; }\n");
            Write("src/vs/lib/lib.vcxproj", Vcx(
                "  <ItemDefinitionGroup><ClCompile><AdditionalIncludeDirectories>include;$(BOOST_ROOT)\\include;%(AdditionalIncludeDirectories)</AdditionalIncludeDirectories></ClCompile></ItemDefinitionGroup>\n" +
                "  <ItemDefinitionGroup Condition=\"'$(Configuration)|$(Platform)'=='Debug|x64'\"><ClCompile><PreprocessorDefinitions>LIB_FAST;%(PreprocessorDefinitions)</PreprocessorDefinitions></ClCompile></ItemDefinitionGroup>\n" +
                "  <ItemDefinitionGroup Condition=\"'$(Configuration)|$(Platform)'=='Release|x64'\"><ClCompile><PreprocessorDefinitions>LIB_NEVER</PreprocessorDefinitions></ClCompile></ItemDefinitionGroup>\n" +
                "  <ItemGroup>\n    <ClCompile Include=\"src\\lib.c\" />\n    <ClCompile Include=\"src\\old.c\"><ExcludedFromBuild Condition=\"'$(Configuration)'=='Debug'\">true</ExcludedFromBuild></ClCompile>\n" +
                "    <ClInclude Include=\"include\\lib.h\" />\n  </ItemGroup>\n"));
            Write("src/vs/app/app.cpp", "extern \"C\" {\n#include \"lib.h\"\n}\n#if defined(FROM_SHEET) && defined(APP_ONLY) && defined(_DEBUG) && defined(UNICODE)\nint start() { return lib_slow(); }\n#endif\n");
            Write("src/vs/app/app.vcxproj", Vcx(
                "  <PropertyGroup Label=\"Configuration\"><CharacterSet>Unicode</CharacterSet></PropertyGroup>\n" +
                "  <PropertyGroup Condition=\"'$(Configuration)'=='Debug'\" Label=\"Configuration\"><UseDebugLibraries>true</UseDebugLibraries></PropertyGroup>\n" +
                "  <ImportGroup Label=\"PropertySheets\"><Import Project=\"..\\props\\common.props\" /><Import Project=\"$(UserRootDir)\\Microsoft.Cpp.$(Platform).user.props\" Condition=\"exists('$(UserRootDir)\\Microsoft.Cpp.$(Platform).user.props')\" /></ImportGroup>\n" +
                "  <ItemDefinitionGroup><ClCompile><AdditionalIncludeDirectories>$(LibRoot)include</AdditionalIncludeDirectories><PreprocessorDefinitions>APP_ONLY;%(PreprocessorDefinitions)</PreprocessorDefinitions><LanguageStandard>stdcpp20</LanguageStandard></ClCompile></ItemDefinitionGroup>\n" +
                "  <ItemGroup><ClCompile Include=\"app.cpp\" /></ItemGroup>\n" +
                "  <ItemGroup><ProjectReference Include=\"..\\lib\\lib.vcxproj\"><Project>{11111111-2222-3333-4444-555555555555}</Project></ProjectReference></ItemGroup>\n"));

            var r = Extractor().Extract(Request());
            // le opzioni: macro del foglio di proprietà, del progetto e della configurazione scelta (Debug|x64, la prima per x64)
            var app = Of(r, "src/vs/app/app.cpp");
            var start = Symbol(app, "start()");
            Assert.AreEqual("function", start.Kind, "FROM_SHEET, APP_ONLY, _DEBUG e UNICODE ci sono tutte");
            var lib = Of(r, "src/vs/lib/src/lib.c");
            Assert.IsTrue(lib.Symbols.Any(s => s.Name == "lib_fast" && s.Kind == "function"), "LIB_FAST è della configurazione letta");
            Assert.AreEqual(Symbol(lib, "lib_slow()").Id, app.Edges.Single(e => e.SourceId == start.Id && e.Relation == "calls").TargetId, "l'intestazione della libreria si trova con la cartella del progetto");

            // di quale progetto è ogni file: quello che lo ELENCA; chi non è elencato da nessuno non ha progetto
            Assert.AreEqual("src/vs/app/app.vcxproj", r.Projects["src/vs/app/app.cpp"]);
            Assert.AreEqual("src/vs/lib/lib.vcxproj", r.Projects["src/vs/lib/src/lib.c"]);
            Assert.AreEqual("src/vs/lib/lib.vcxproj", r.Projects["src/vs/lib/include/lib.h"]);
            Assert.AreEqual("", r.Projects["src/geo/main.cpp"]);
            // escluso dalla compilazione in Debug: nessuna opzione del progetto, come un sorgente che il progetto non nomina
            Assert.AreEqual("", r.Projects["src/vs/lib/src/old.c"]);

            string Of2(string kind, string piece) => Enumerable.Range(0, r.Warnings.Count).Where(k => r.Warnings.KindAt(k) == kind).Select(k => r.Warnings[k]).SingleOrDefault(w => w.Contains(piece));
            StringAssert.Contains(Of2(CodeWarnings.OptionsAssumed, "app.vcxproj analysed"), "Debug|x64 configuration (it has 3: Debug|Win32, Debug|x64, Release|x64)");
            StringAssert.Contains(Of2(CodeWarnings.LibraryMissing, "MSBuild macros"), "$(BOOST_ROOT)");
            Assert.IsNull(Of2(CodeWarnings.LibraryMissing, "$(UserRootDir)"), "un foglio di Microsoft che non c'è non è un problema del progetto");
            var assumed = Of2(CodeWarnings.OptionsAssumed, "default options");
            StringAssert.Contains(assumed, "4 sources out of 6");
            StringAssert.Contains(assumed, "src/vs/lib/src/old.c");
            if (!OperatingSystem.IsWindows()) Assert.IsNotNull(Of2(CodeWarnings.LibraryMissing, "outside Windows"));

            var loaded = ClangVcxProjects.Load(Path.Combine(_project, "src", "vs", "app", "app.vcxproj"));
            CollectionAssert.AreEqual(new[] { Path.Combine(_project, "src", "vs", "lib", "lib.vcxproj") }, loaded.References);
            CollectionAssert.Contains(loaded.Sources.Values.Single(), "-std=c++20");
            CollectionAssert.Contains(loaded.Sources.Values.Single(), "--target=x86_64-pc-windows-msvc");
        }

        [TestMethod]
        public void Evaluate_the_conditions_visual_cpp_projects_really_use()
        {
            Assert.IsTrue(ClangVcxProjects.Condition("'Debug|x64'=='Debug|x64'"));
            Assert.IsTrue(ClangVcxProjects.Condition("'debug' == 'Debug' And 'x64'!='Win32'"));
            Assert.IsFalse(ClangVcxProjects.Condition("'Release|x64'=='Debug|x64'"));
            Assert.IsTrue(ClangVcxProjects.Condition("'a'=='b' Or ('c'=='c')"));
            Assert.IsTrue(ClangVcxProjects.Condition("'$(NeverDefined)'==''"), "una proprietà mai definita vale la stringa vuota");
            Assert.IsFalse(ClangVcxProjects.Condition("exists('$(UserRootDir)\\x.props')"));
            Assert.IsTrue(ClangVcxProjects.Condition($"Exists('{_project}')"));
            Assert.IsFalse(ClangVcxProjects.Condition("$([System.String]::Copy('x').Contains('x'))"), "una forma che non si sa leggere non vale");
        }

        [TestMethod]
        public void Keep_from_a_compile_line_only_what_changes_the_meaning_of_the_source()
        {
            var dir = Path.Combine(_root, "b");
            string Abs(string rel) => Path.GetFullPath(rel, dir);
            CollectionAssert.AreEqual(
                new[] { "-DNAME=\"a b\"", "-DX", "-I", Abs("inc"), "-isystem", Abs("../sdk"), "-std=gnu++20", "-include", Abs("pre.h"), "-fno-rtti", "-UDEBUG" },
                ClangCompileCommands.Meaningful(ClangCompileCommands.Split("/usr/bin/g++ -O2 -g -Wall '-DNAME=\"a b\"' -D X -Iinc -isystem ../sdk -std=gnu++20 -include pre.h -fno-rtti -fPIC -MD -MF x.d -UDEBUG -c a.cpp -o a.o", windows: false), dir));
            // cl.exe: le opzioni con la barra si traducono; su Windows la barra rovesciata è un percorso, non una protezione
            var cl = ClangCompileCommands.Split("\"C:\\VS\\cl.exe\" /nologo /Zi /Iinc /DWIN32 /D \"NAME=\\\"x\\\"\" /std:c++latest /FIpre.h /EHsc /c a.cpp", windows: true);
            Assert.AreEqual("C:\\VS\\cl.exe", cl[0]);
            CollectionAssert.AreEqual(new[] { "-I", Abs("inc"), "-DWIN32", "-DNAME=\"x\"", "-std=c++23", "-include", Abs("pre.h") }, ClangCompileCommands.Meaningful(cl, dir));
            CollectionAssert.AreEqual(new[] { "a b", "c\\d", "e'f" }, ClangCompileCommands.Split("\"a b\" c\\\\d \"e'f\"", windows: false));
        }

        /// <summary>
        /// Sonda a mano su un progetto vero: <c>MDE_CPP_SRC</c> = la cartella. Stampa tempi, conteggi, avvisi e le destinazioni
        /// che nessun file dichiara dopo gli id per file (devono essere zero). Senza variabile: Inconclusive.
        /// </summary>
        [TestMethod]
        public void Probe_a_real_tree()
        {
            var src = Environment.GetEnvironmentVariable("MDE_CPP_SRC");
            if (string.IsNullOrEmpty(src)) Assert.Inconclusive("MDE_CPP_SRC non impostata");
            var catalog = CodeLanguageCatalog.BuiltIn;
            var files = Directory.GetFiles(src, "*", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar) && catalog.ForFile(f)?.Id == CodeLanguages.Cpp)
                .OrderBy(f => f, StringComparer.Ordinal).Select(f => new CodeSourceFile(f, CodeGraphPaths.ToProjectRelative(src, f))).ToList();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var r = Extractor().Extract(new CodeExtractionRequest { ProjectPath = src, AllFiles = files, FilesToEmit = files });
            watch.Stop();
            var declarations = new CodeDeclarations();
            foreach (var (file, script) in r.Scripts) declarations.Add(file.LogicalPath, script);
            var unresolved = 0;
            foreach (var (file, script) in r.Scripts)
            {
                unresolved += CodeFileScope.Apply(script, declarations);
                CodeBodyHash.Apply(script, File.ReadAllText(file.AbsolutePath));
                CodeScriptParser.Parse(CodeScriptWriter.Serialize(script), file.LogicalPath);
            }
            var symbols = r.Scripts.SelectMany(s => s.Script.Symbols).ToList();
            var edges = r.Scripts.SelectMany(s => s.Script.Edges).ToList();
            Console.WriteLine($"{files.Count} file, {watch.Elapsed.TotalSeconds:0.0} s, {GC.GetTotalMemory(false) / 1048576} MB gestiti");
            Console.WriteLine("simboli: " + string.Join(", ", symbols.GroupBy(s => s.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
            Console.WriteLine("relazioni: " + string.Join(", ", edges.GroupBy(e => e.Relation + "/" + e.Confidence).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
            Console.WriteLine($"dichiarati in più file: {declarations.Shared.Count}; destinazioni non dichiarate: {unresolved}");
            Console.WriteLine("esterni più chiamati: " + string.Join(", ", symbols.Where(s => s.Kind == "external").GroupBy(s => s.QualifiedName).OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key}×{g.Count()}")));
            foreach (var w in r.Warnings) Console.WriteLine("AVVISO " + (w.Length > 700 ? w[..700] + "…" : w));
            Assert.AreEqual(0, unresolved);
        }
    }
}
