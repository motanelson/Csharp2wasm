
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

class Program
{
    static int Main(string[] args)
    {
        Console.BackgroundColor=ConsoleColor.White;
        Console.ForegroundColor=ConsoleColor.Black;
        
        Console.OutputEncoding = Encoding.UTF8;
        Console.Clear();

        

        if (args.Length != 2)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("SharpWasm.exe input.cs output.wasm");
            return 1;
        }

        string input = args[0];
        string output = args[1];

        try
        {
            if (!File.Exists(input))
                throw new Exception("Input file not found: " + input);

            string source = File.ReadAllText(input);

            Console.WriteLine("Input : " + input);
            Console.WriteLine("Output: " + output);
            Console.WriteLine();

            var compiler = new WasmCompiler();
            byte[] wasm = compiler.Compile(source);

            File.WriteAllBytes(output, wasm);

            Console.WriteLine("Compilation successful.");
            Console.WriteLine("WebAssembly size: " + wasm.Length + " bytes");
            Console.WriteLine("Output file: " + Path.GetFullPath(output));

            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("COMPILATION ERROR:");
            Console.WriteLine(ex.Message);
            return 1;
        }
    }
}

enum TokenKind
{
    Identifier,
    Number,
    String,
    Symbol,
    End
}

class Token
{
    public TokenKind Kind;
    public string Value;
    public int Line;

    public Token(TokenKind kind, string value, int line)
    {
        Kind = kind;
        Value = value;
        Line = line;
    }
}

class Lexer
{
    private readonly string source;
    private int pos;
    private int line = 1;

    public Lexer(string source)
    {
        this.source = source;
    }

    public List<Token> Tokenize()
    {
        var result = new List<Token>();

        while (pos < source.Length)
        {
            char c = source[pos];

            if (char.IsWhiteSpace(c))
            {
                if (c == '\n') line++;
                pos++;
                continue;
            }

            if (c == '/' && Peek(1) == '/')
            {
                while (pos < source.Length && source[pos] != '\n')
                    pos++;

                continue;
            }

            if (c == '/' && Peek(1) == '*')
            {
                pos += 2;

                while (pos < source.Length &&
                       !(source[pos] == '*' && Peek(1) == '/'))
                {
                    if (source[pos] == '\n') line++;
                    pos++;
                }

                pos += 2;
                continue;
            }

            if (c == '"')
            {
                pos++;
                var value = new StringBuilder();

                while (pos < source.Length && source[pos] != '"')
                {
                    if (source[pos] == '\\')
                    {
                        pos++;

                        if (pos >= source.Length)
                            break;

                        char e = source[pos++];

                        switch (e)
                        {
                            case 'n': value.Append('\n'); break;
                            case 'r': value.Append('\r'); break;
                            case 't': value.Append('\t'); break;
                            case '\\': value.Append('\\'); break;
                            case '"': value.Append('"'); break;
                            default: value.Append(e); break;
                        }
                    }
                    else
                    {
                        if (source[pos] == '\n') line++;
                        value.Append(source[pos++]);
                    }
                }

                if (pos >= source.Length)
                    throw Error("Unterminated string");

                pos++;

                result.Add(new Token(TokenKind.String,
                    value.ToString(), line));

                continue;
            }

            if (char.IsDigit(c))
            {
                int start = pos;
                bool floating = false;

                while (pos < source.Length &&
                       (char.IsDigit(source[pos]) ||
                        source[pos] == '.'))
                {
                    if (source[pos] == '.')
                    {
                        if (floating)
                            throw Error("Invalid number");

                        floating = true;
                    }

                    pos++;
                }

                result.Add(new Token(TokenKind.Number,
                    source.Substring(start, pos - start), line));

                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                int start = pos++;

                while (pos < source.Length &&
                       (char.IsLetterOrDigit(source[pos]) ||
                        source[pos] == '_'))
                    pos++;

                result.Add(new Token(TokenKind.Identifier,
                    source.Substring(start, pos - start), line));

                continue;
            }

            string two = pos + 1 < source.Length
                ? source.Substring(pos, 2)
                : "";

            string[] operators =
            {
                "==", "!=", "<=", ">=", "&&", "||",
                "++", "--", "+=", "-=", "*=", "/=",
                "<<", ">>"
            };

            if (operators.Contains(two))
            {
                result.Add(new Token(TokenKind.Symbol, two, line));
                pos += 2;
                continue;
            }

            if ("+-*/%<>=!&|^~;:,(){}.[]".Contains(c))
            {
                result.Add(new Token(TokenKind.Symbol,
                    c.ToString(), line));

                pos++;
                continue;
            }

            throw Error("Unexpected character: " + c);
        }

        result.Add(new Token(TokenKind.End, "", line));
        return result;
    }

    private char Peek(int offset)
    {
        int p = pos + offset;
        return p < source.Length ? source[p] : '\0';
    }

    private Exception Error(string message)
    {
        return new Exception("Line " + line + ": " + message);
    }
}

abstract class Expr { }

class NumberExpr : Expr
{
    public string Value;
    public bool IsFloat;

    public NumberExpr(string value, bool isFloat)
    {
        Value = value;
        IsFloat = isFloat;
    }
}

class StringExpr : Expr
{
    public string Value;
    public StringExpr(string value) { Value = value; }
}

class VariableExpr : Expr
{
    public string Name;
    public VariableExpr(string name) { Name = name; }
}

class UnaryExpr : Expr
{
    public string Op;
    public Expr Value;

    public UnaryExpr(string op, Expr value)
    {
        Op = op;
        Value = value;
    }
}

class BinaryExpr : Expr
{
    public string Op;
    public Expr Left;
    public Expr Right;

    public BinaryExpr(string op, Expr left, Expr right)
    {
        Op = op;
        Left = left;
        Right = right;
    }
}

class AssignExpr : Expr
{
    public string Name;
    public string Op;
    public Expr Value;

    public AssignExpr(string name, string op, Expr value)
    {
        Name = name;
        Op = op;
        Value = value;
    }
}

class CallExpr : Expr
{
    public string Name;
    public List<Expr> Args;

    public CallExpr(string name, List<Expr> args)
    {
        Name = name;
        Args = args;
    }
}

abstract class Statement { }

class BlockStmt : Statement
{
    public List<Statement> Statements = new List<Statement>();
}

class VarStmt : Statement
{
    public string Type;
    public string Name;
    public Expr Init;
}

class ExprStmt : Statement
{
    public Expr Value;
}

class ReturnStmt : Statement
{
    public Expr Value;
}

class IfStmt : Statement
{
    public Expr Condition;
    public Statement Then;
    public Statement Else;
}

class WhileStmt : Statement
{
    public Expr Condition;
    public Statement Body;
}

class ForStmt : Statement
{
    public Statement Init;
    public Expr Condition;
    public Statement Step;
    public Statement Body;
}

class BreakStmt : Statement { }
class ContinueStmt : Statement { }

class Parameter
{
    public string Name;
    public string Type;
}

class Function
{
    public string Name;
    public string ReturnType;
    public List<Parameter> Parameters = new List<Parameter>();
    public BlockStmt Body;
}

class Parser
{
    private readonly List<Token> tokens;
    private int pos;

    public Parser(List<Token> tokens)
    {
        this.tokens = tokens;
    }

    Token Peek(int offset = 0)
    {
        int p = pos + offset;
        return p < tokens.Count ? tokens[p] : tokens[tokens.Count - 1];
    }

    Token Next()
    {
        return tokens[pos++];
    }

    bool Match(string value)
    {
        if (Peek().Value == value)
        {
            pos++;
            return true;
        }

        return false;
    }

    Token Expect(string value)
    {
        if (Peek().Value != value)
            throw Error("Expected '" + value +
                        "', found '" + Peek().Value + "'");

        return Next();
    }

    Exception Error(string message)
    {
        return new Exception("Line " + Peek().Line + ": " + message);
    }

    public List<Function> Parse()
    {
        var functions = new List<Function>();

        while (Peek().Kind != TokenKind.End)
        {
            if (Match("using"))
            {
                while (Peek().Kind != TokenKind.End && !Match(";"))
                    Next();

                continue;
            }

            if (Match("namespace"))
            {
                while (Peek().Kind != TokenKind.End &&
                       Peek().Value != "{")
                    Next();

                Expect("{");

                while (!Match("}"))
                    ParseClass(functions);

                continue;
            }

            ParseClass(functions);
        }

        return functions;
    }

    void ParseClass(List<Function> functions)
    {
        while (Peek().Value == "public" ||
               Peek().Value == "private" ||
               Peek().Value == "internal" ||
               Peek().Value == "static")
            Next();

        Expect("class");

        if (Peek().Kind != TokenKind.Identifier)
            throw Error("Expected class name");

        Next();
        Expect("{");

        while (!Match("}"))
        {
            if (Peek().Kind == TokenKind.End)
                throw Error("Unexpected end of class");

            while (Peek().Value == "public" ||
                   Peek().Value == "private" ||
                   Peek().Value == "protected" ||
                   Peek().Value == "static")
                Next();

            string returnType = Next().Value;

            if (!IsType(returnType))
                throw Error("Unsupported type: " + returnType);

            string name = Next().Value;

            if (Peek().Value != "(")
                throw Error("Only methods are supported");

            Expect("(");

            var fn = new Function
            {
                Name = name,
                ReturnType = ConvertType(returnType)
            };

            if (!Match(")"))
            {
                do
                {
                    string pt = Next().Value;
                    string pn = Next().Value;

                    if (!IsType(pt))
                        throw Error("Invalid parameter type");

                    fn.Parameters.Add(new Parameter
                    {
                        Name = pn,
                        Type = ConvertType(pt)
                    });

                } while (Match(","));

                Expect(")");
            }

            fn.Body = ParseBlock();
            functions.Add(fn);
        }
    }

    bool IsType(string type)
    {
        return type == "int" ||
               type == "double" ||
               type == "bool" ||
               type == "void";
    }

    string ConvertType(string type)
    {
        if (type == "int" || type == "bool") return "i32";
        if (type == "double") return "f64";
        if (type == "void") return "void";

        throw Error("Unsupported type: " + type);
    }

    BlockStmt ParseBlock()
    {
        Expect("{");

        var block = new BlockStmt();

        while (!Match("}"))
        {
            if (Peek().Kind == TokenKind.End)
                throw Error("Unexpected end of block");

            block.Statements.Add(ParseStatement());
        }

        return block;
    }

    Statement ParseStatement()
    {
        if (Peek().Value == "{")
            return ParseBlock();

        if (Match("if"))
        {
            Expect("(");
            Expr cond = ParseExpression();
            Expect(")");

            var stmt = new IfStmt
            {
                Condition = cond,
                Then = ParseStatement()
            };

            if (Match("else"))
                stmt.Else = ParseStatement();

            return stmt;
        }

        if (Match("while"))
        {
            Expect("(");
            Expr cond = ParseExpression();
            Expect(")");

            return new WhileStmt
            {
                Condition = cond,
                Body = ParseStatement()
            };
        }

        if (Match("for"))
        {
            Expect("(");

            Statement init = null;

            if (!Match(";"))
            {
                if (IsType(Peek().Value))
                {
                    init = ParseVariable(false);
                }
                else
                {
                    init = new ExprStmt
                    {
                        Value = ParseExpression()
                    };

                    Expect(";");
                }
            }

            Expr condition = null;

            if (!Match(";"))
            {
                condition = ParseExpression();
                Expect(";");
            }

            Statement step = null;

            if (!Match(")"))
            {
                step = new ExprStmt
                {
                    Value = ParseExpression()
                };

                Expect(")");
            }

            return new ForStmt
            {
                Init = init,
                Condition = condition,
                Step = step,
                Body = ParseStatement()
            };
        }

        if (Match("return"))
        {
            Expr value = null;

            if (!Match(";"))
            {
                value = ParseExpression();
                Expect(";");
            }

            return new ReturnStmt { Value = value };
        }

        if (Match("break"))
        {
            Expect(";");
            return new BreakStmt();
        }

        if (Match("continue"))
        {
            Expect(";");
            return new ContinueStmt();
        }

        if (IsType(Peek().Value) && Peek().Value != "void")
            return ParseVariable(true);

        Expr expression = ParseExpression();
        Expect(";");

        return new ExprStmt { Value = expression };
    }

    Statement ParseVariable(bool consumeSemicolon)
    {
        string type = ConvertType(Next().Value);
        string name = Next().Value;

        Expr init = null;

        if (Match("="))
            init = ParseExpression();

        if (consumeSemicolon)
            Expect(";");

        return new VarStmt
        {
            Type = type,
            Name = name,
            Init = init
        };
    }

    Expr ParseExpression()
    {
        return ParseAssignment();
    }

    Expr ParseAssignment()
    {
        Expr left = ParseBinary(0);

        string op = Peek().Value;

        if (op == "=" || op == "+=" || op == "-=" ||
            op == "*=" || op == "/=")
        {
            Next();

            if (!(left is VariableExpr variable))
                throw Error("Invalid assignment");

            Expr right = ParseAssignment();

            return new AssignExpr(variable.Name, op, right);
        }

        return left;
    }

    int Precedence(string op)
    {
        switch (op)
        {
            case "||": return 1;
            case "&&": return 2;
            case "|": return 3;
            case "^": return 4;
            case "&": return 5;
            case "==":
            case "!=": return 6;
            case "<":
            case ">":
            case "<=":
            case ">=": return 7;
            case "<<":
            case ">>": return 8;
            case "+":
            case "-": return 9;
            case "*":
            case "/":
            case "%": return 10;
            default: return 0;
        }
    }

    Expr ParseBinary(int min)
    {
        Expr left = ParseUnary();

        while (Precedence(Peek().Value) > min)
        {
            string op = Next().Value;
            int precedence = Precedence(op);

            Expr right = ParseBinary(precedence);

            left = new BinaryExpr(op, left, right);
        }

        return left;
    }

    Expr ParseUnary()
    {
        if (Match("-"))
            return new UnaryExpr("-", ParseUnary());

        if (Match("!"))
            return new UnaryExpr("!", ParseUnary());

        if (Match("++"))
        {
            if (!(ParseUnary() is VariableExpr))
                throw Error("Invalid increment");
        }

        return ParsePrimary();
    }

    Expr ParsePrimary()
    {
        if (Match("("))
        {
            Expr e = ParseExpression();
            Expect(")");
            return e;
        }

        Token t = Next();

        if (t.Kind == TokenKind.Number)
            return new NumberExpr(t.Value, t.Value.Contains("."));

        if (t.Kind == TokenKind.String)
            return new StringExpr(t.Value);

        if (t.Value == "true")
            return new NumberExpr("1", false);

        if (t.Value == "false")
            return new NumberExpr("0", false);

        if (t.Kind == TokenKind.Identifier)
        {
            string name = t.Value;

            while (Match("."))
                name += "." + Next().Value;

            if (Match("("))
            {
                var args = new List<Expr>();

                if (!Match(")"))
                {
                    do
                    {
                        args.Add(ParseExpression());
                    }
                    while (Match(","));

                    Expect(")");
                }

                return new CallExpr(name, args);
            }

            if (Match("++"))
                return new AssignExpr(name, "+=",
                    new NumberExpr("1", false));

            if (Match("--"))
                return new AssignExpr(name, "-=",
                    new NumberExpr("1", false));

            return new VariableExpr(name);
        }

        throw Error("Unexpected expression: " + t.Value);
    }
}

class WasmCompiler
{
    const byte I32 = 0x7f;
    const byte F64 = 0x7c;
    const byte VOID = 0x40;

    class WasmType
    {
        public List<string> Parameters;
        public string Result;
    }

    class Local
    {
        public int Index;
        public string Type;
    }

    class Loop
    {
        public int BreakDepth;
        public int ContinueDepth;
    }

    class StringData
    {
        public int Pointer;
        public byte[] Bytes;
    }

    readonly List<WasmType> types = new List<WasmType>();
    readonly Dictionary<string, int> typeIndices =
        new Dictionary<string, int>();

    readonly Dictionary<string, int> functionIndices =
        new Dictionary<string, int>();

    readonly Dictionary<string, Function> functions =
        new Dictionary<string, Function>();

    readonly List<StringData> strings = new List<StringData>();
    readonly Dictionary<string, int> stringPointers =
        new Dictionary<string, int>();

    readonly List<byte[]> bodies = new List<byte[]>();

    readonly List<byte> code = new List<byte>();
    readonly List<string> extraLocals = new List<string>();

    Dictionary<string, Local> locals;
    List<Loop> loops;

    Function currentFunction;
    int blockDepth;
    int memoryCursor;

    public byte[] Compile(string source)
    {
        var lexer = new Lexer(source);
        var parser = new Parser(lexer.Tokenize());

        List<Function> parsed = parser.Parse();

        if (parsed.Count == 0)
            throw new Exception("No methods found");

        foreach (Function f in parsed)
        {
            if (functions.ContainsKey(f.Name))
                throw new Exception("Duplicate method: " + f.Name);

            functions.Add(f.Name, f);
        }

        functionIndices["print_i32"] = 0;
        functionIndices["print_f64"] = 1;
        functionIndices["print_str"] = 2;

        for (int i = 0; i < parsed.Count; i++)
            functionIndices[parsed[i].Name] = i + 3;

        AddType(new[] { "i32", "i32" }, "void");
        AddType(new[] { "f64", "i32" }, "void");
        AddType(new[] { "i32", "i32", "i32" }, "void");

        foreach (Function f in parsed)
            AddType(f.Parameters.Select(p => p.Type).ToArray(),
                f.ReturnType);

        foreach (Function f in parsed)
            CompileFunction(f);

        return BuildModule(parsed);
    }

    void AddType(IEnumerable<string> parameters, string result)
    {
        string[] p = parameters.ToArray();
        string key = string.Join(",", p) + "=>" + result;

        if (typeIndices.ContainsKey(key))
            return;

        typeIndices[key] = types.Count;

        types.Add(new WasmType
        {
            Parameters = p.ToList(),
            Result = result
        });
    }

    int GetTypeIndex(IEnumerable<string> parameters, string result)
    {
        string key = string.Join(",", parameters) + "=>" + result;
        return typeIndices[key];
    }

    static byte TypeByte(string type)
    {
        switch (type)
        {
            case "i32": return I32;
            case "f64": return F64;
            case "void": return VOID;
            default: throw new Exception("Unknown type: " + type);
        }
    }

    static byte[] Uleb(int value)
    {
        var result = new List<byte>();
        uint n = unchecked((uint)value);

        do
        {
            byte b = (byte)(n & 0x7f);
            n >>= 7;

            if (n != 0) b |= 0x80;

            result.Add(b);
        }
        while (n != 0);

        return result.ToArray();
    }

    static byte[] Sleb(int value)
    {
        var result = new List<byte>();
        int n = value;
        bool more = true;

        while (more)
        {
            byte b = (byte)(n & 0x7f);
            n >>= 7;

            if ((n == 0 && (b & 0x40) == 0) ||
                (n == -1 && (b & 0x40) != 0))
                more = false;
            else
                b |= 0x80;

            result.Add(b);
        }

        return result.ToArray();
    }

    static byte[] F64Bytes(double value)
    {
        return BitConverter.GetBytes(value);
    }

    static byte[] Utf8(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);

        return Uleb(bytes.Length).Concat(bytes).ToArray();
    }

    static byte[] Section(byte id, byte[] payload)
    {
        return new[] { id }
            .Concat(Uleb(payload.Length))
            .Concat(payload)
            .ToArray();
    }

    void Emit(params byte[] bytes)
    {
        code.AddRange(bytes);
    }

    void EmitInt(int value)
    {
        Emit(0x41);
        Emit(Sleb(value));
    }

    void EmitDouble(double value)
    {
        Emit(0x44);
        Emit(F64Bytes(value));
    }

    int InternString(string value)
    {
        if (stringPointers.TryGetValue(value, out int existing))
            return existing;

        byte[] bytes = Encoding.UTF8.GetBytes(value);
        int ptr = memoryCursor;

        strings.Add(new StringData
        {
            Pointer = ptr,
            Bytes = bytes
        });

        stringPointers[value] = ptr;
        memoryCursor += bytes.Length;

        return ptr;
    }

    Local Allocate(string name, string type)
    {
        if (locals.TryGetValue(name, out Local existing))
            return existing;

        int index = currentFunction.Parameters.Count + extraLocals.Count;

        extraLocals.Add(type);

        var local = new Local
        {
            Index = index,
            Type = type
        };

        locals[name] = local;

        return local;
    }

    Local GetLocal(string name)
    {
        if (!locals.TryGetValue(name, out Local local))
            throw new Exception("Undefined variable: " + name);

        return local;
    }

    void CompileFunction(Function fn)
    {
        currentFunction = fn;

        locals = new Dictionary<string, Local>();
        var extraLocals = new List<string>();
        loops = new List<Loop>();

        code.Clear();
        blockDepth = 0;

        for (int i = 0; i < fn.Parameters.Count; i++)
        {
            Parameter p = fn.Parameters[i];

            locals[p.Name] = new Local
            {
                Index = i,
                Type = p.Type
            };
        }

        CompileStatement(fn.Body);

        Emit(0x0b);

        var groups = new List<(int count, string type)>();

        foreach (string t in extraLocals)
        {
            if (groups.Count > 0 && groups[groups.Count - 1].type == t)
            {
                var old = groups[groups.Count - 1];
                groups[groups.Count - 1] = (old.count + 1, t);
            }
            else
            {
                groups.Add((1, t));
            }
        }

        var body = new List<byte>();

        body.AddRange(Uleb(groups.Count));

        foreach (var group in groups)
        {
            body.AddRange(Uleb(group.count));
            body.Add(TypeByte(group.type));
        }

        body.AddRange(code);

        bodies.Add(Uleb(body.Count).Concat(body).ToArray());
    }

    string Infer(Expr expr)
    {
        if (expr is NumberExpr n)
            return n.IsFloat ? "f64" : "i32";

        if (expr is StringExpr)
            return "i32";

        if (expr is VariableExpr v)
            return GetLocal(v.Name).Type;

        if (expr is AssignExpr a)
            return GetLocal(a.Name).Type;

        if (expr is UnaryExpr u)
            return u.Op == "!" ? "i32" : Infer(u.Value);

        if (expr is BinaryExpr b)
        {
            if (new[] { "==", "!=", "<", ">", "<=", ">=",
                        "%", "&", "|", "^", "<<", ">>",
                        "&&", "||" }.Contains(b.Op))
                return "i32";

            return Infer(b.Left) == "f64" ||
                   Infer(b.Right) == "f64" ? "f64" : "i32";
        }

        if (expr is CallExpr c)
        {
            if (c.Name == "Math.Sqrt")
                return "f64";

            if (c.Name == "Math.Abs")
                return Infer(c.Args[0]);

            if (functions.TryGetValue(c.Name, out Function fn))
                return fn.ReturnType;
        }

        return "i32";
    }

    void Convert(string from, string to)
    {
        if (from == to) return;

        if (from == "i32" && to == "f64")
            Emit(0xb7);
        else if (from == "f64" && to == "i32")
            Emit(0xaa);
        else
            throw new Exception("Unsupported conversion: " + from + " -> " + to);
    }

    string CompileExpression(Expr expr, string expected = null)
    {
        string actual = Infer(expr);

        if (expr is NumberExpr number)
        {
            if (number.IsFloat)
                EmitDouble(double.Parse(number.Value, CultureInfo.InvariantCulture));
            else
                EmitInt(int.Parse(number.Value, CultureInfo.InvariantCulture));
        }
        else if (expr is StringExpr str)
        {
            int ptr = InternString(str.Value);
            EmitInt(ptr);
        }
        else if (expr is VariableExpr variable)
        {
            Local loc = GetLocal(variable.Name);
            Emit(0x20);
            Emit(Uleb(loc.Index));
            actual = loc.Type;
        }
        else if (expr is AssignExpr assignment)
        {
            Local loc = GetLocal(assignment.Name);

            if (assignment.Op == "=")
            {
                CompileExpression(assignment.Value, loc.Type);
            }
            else
            {
                Emit(0x20);
                Emit(Uleb(loc.Index));

                string op = assignment.Op.Substring(0, 1);

                CompileExpression(assignment.Value, loc.Type);
                EmitBinaryOperator(op, loc.Type);
            }

            Emit(0x22);
            Emit(Uleb(loc.Index));
            actual = loc.Type;
        }
        else if (expr is UnaryExpr unary)
        {
            if (unary.Op == "!")
            {
                CompileExpression(unary.Value, "i32");
                Emit(0x45);
                actual = "i32";
            }
            else if (unary.Op == "-")
            {
                if (actual == "f64")
                {
                    CompileExpression(unary.Value, "f64");
                    Emit(0x9a);
                }
                else
                {
                    EmitInt(0);
                    CompileExpression(unary.Value, "i32");
                    Emit(0x6b);
                }
            }
        }
        else if (expr is BinaryExpr binary)
        {
            string type = Infer(binary);

            if (binary.Op == "&&" || binary.Op == "||")
            {
                CompileExpression(binary.Left, "i32");
                Emit(0x04, 0x7f);

                if (binary.Op == "&&")
                {
                    CompileExpression(binary.Right, "i32");
                    Emit(0x05);
                    EmitInt(0);
                }
                else
                {
                    EmitInt(1);
                    Emit(0x05);
                    CompileExpression(binary.Right, "i32");
                }

                Emit(0x0b);
                actual = "i32";
            }
            else
            {
                CompileExpression(binary.Left, type);
                CompileExpression(binary.Right, type);

                EmitBinaryOperator(binary.Op, type);

                actual = new[] { "==", "!=", "<", ">", "<=", ">=" }
                    .Contains(binary.Op) ? "i32" : type;
            }
        }
        else if (expr is CallExpr call)
        {
            if (call.Name == "Console.Write" ||
                call.Name == "Console.WriteLine")
            {
                int nl = call.Name == "Console.WriteLine" ? 1 : 0;

                if (call.Args.Count == 0)
                {
                    EmitInt(0);
                    EmitInt(0);
                    EmitInt(nl);
                    Emit(0x10);
                    Emit(Uleb(2));
                }
                else if (call.Args[0] is StringExpr text)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(text.Value);
                    int ptr = InternString(text.Value);

                    EmitInt(ptr);
                    EmitInt(bytes.Length);
                    EmitInt(nl);
                    Emit(0x10);
                    Emit(Uleb(2));
                }
                else
                {
                    string t = Infer(call.Args[0]);

                    CompileExpression(call.Args[0], t);
                    EmitInt(nl);
                    Emit(0x10);
                    Emit(Uleb(t == "f64" ? 1 : 0));
                }

                actual = "void";
            }
            else if (call.Name == "Math.Sqrt")
            {
                CompileExpression(call.Args[0], "f64");
                Emit(0x9f);
                actual = "f64";
            }
            else if (call.Name == "Math.Abs")
            {
                string t = Infer(call.Args[0]);

                if (t == "f64")
                {
                    CompileExpression(call.Args[0], "f64");
                    Emit(0x99);
                }
                else
                {
                    CompileExpression(call.Args[0], "i32");

                    Local temp = Allocate("__abs" + extraLocals.Count, "i32");

                    Emit(0x22);
                    Emit(Uleb(temp.Index));

                    EmitInt(0);
                    Emit(0x48);
                    Emit(0x04, 0x7f);

                    EmitInt(0);
                    Emit(0x20);
                    Emit(Uleb(temp.Index));
                    Emit(0x6b);

                    Emit(0x05);

                    Emit(0x20);
                    Emit(Uleb(temp.Index));

                    Emit(0x0b);
                }

                actual = t;
            }
            else
            {
                if (!functions.TryGetValue(call.Name, out Function target))
                    throw new Exception("Unknown method: " + call.Name);

                if (target.Parameters.Count != call.Args.Count)
                    throw new Exception("Wrong argument count for " + call.Name);

                for (int i = 0; i < call.Args.Count; i++)
                    CompileExpression(call.Args[i], target.Parameters[i].Type);

                Emit(0x10);
                Emit(Uleb(functionIndices[call.Name]));

                actual = target.ReturnType;
            }
        }

        if (expected != null && expected != "void" && actual != expected)
            Convert(actual, expected);

        return expected ?? actual;
    }

    void EmitBinaryOperator(string op, string type)
    {
        if (type == "f64")
        {
            byte b;

            switch (op)
            {
                case "+": b = 0xa0; break;
                case "-": b = 0xa1; break;
                case "*": b = 0xa2; break;
                case "/": b = 0xa3; break;
                case "==": b = 0x61; break;
                case "!=": b = 0x62; break;
                case "<": b = 0x63; break;
                case ">": b = 0x64; break;
                case "<=": b = 0x65; break;
                case ">=": b = 0x66; break;
                default: throw new Exception("Unsupported f64 operator: " + op);
            }

            Emit(b);
            return;
        }

        byte codeByte;

        switch (op)
        {
            case "+": codeByte = 0x6a; break;
            case "-": codeByte = 0x6b; break;
            case "*": codeByte = 0x6c; break;
            case "/": codeByte = 0x6d; break;
            case "%": codeByte = 0x6f; break;
            case "&": codeByte = 0x71; break;
            case "|": codeByte = 0x72; break;
            case "^": codeByte = 0x73; break;
            case "<<": codeByte = 0x74; break;
            case ">>": codeByte = 0x75; break;
            case "==": codeByte = 0x46; break;
            case "!=": codeByte = 0x47; break;
            case "<": codeByte = 0x48; break;
            case ">": codeByte = 0x4a; break;
            case "<=": codeByte = 0x4c; break;
            case ">=": codeByte = 0x4e; break;
            default: throw new Exception("Unsupported i32 operator: " + op);
        }

        Emit(codeByte);
    }

    void CompileStatement(Statement stmt)
    {
        if (stmt is BlockStmt block)
        {
            foreach (Statement s in block.Statements)
                CompileStatement(s);
        }
        else if (stmt is VarStmt variable)
        {
            Local loc = Allocate(variable.Name, variable.Type);

            if (variable.Init != null)
            {
                CompileExpression(variable.Init, variable.Type);
                Emit(0x21);
                Emit(Uleb(loc.Index));
            }
        }
        else if (stmt is ExprStmt expression)
        {
            string t = CompileExpression(expression.Value);

            if (t != "void")
                Emit(0x1a);
        }
        else if (stmt is ReturnStmt ret)
        {
            if (ret.Value != null)
                CompileExpression(ret.Value, currentFunction.ReturnType);

            Emit(0x0f);
        }
        else if (stmt is IfStmt conditional)
        {
            CompileExpression(conditional.Condition, "i32");

            Emit(0x04, 0x40);
            blockDepth++;

            CompileStatement(conditional.Then);

            blockDepth--;

            if (conditional.Else != null)
            {
                Emit(0x05);
                blockDepth++;

                CompileStatement(conditional.Else);

                blockDepth--;
            }

            Emit(0x0b);
        }
        else if (stmt is WhileStmt loop)
        {
            int breakDepth = blockDepth;

            Emit(0x02, 0x40);
            blockDepth++;

            int continueDepth = blockDepth;

            Emit(0x03, 0x40);
            blockDepth++;

            CompileExpression(loop.Condition, "i32");
            Emit(0x45);

            Emit(0x0d);
            Emit(Uleb(blockDepth - breakDepth - 1));

            loops.Add(new Loop
            {
                BreakDepth = breakDepth,
                ContinueDepth = continueDepth
            });

            CompileStatement(loop.Body);

            loops.RemoveAt(loops.Count - 1);

            Emit(0x0c);
            Emit(Uleb(blockDepth - continueDepth - 1));

            blockDepth--;
            Emit(0x0b);

            blockDepth--;
            Emit(0x0b);
        }
        else if (stmt is ForStmt loopss)
        {
            if (loopss.Init != null)
                CompileStatement(loopss.Init);

            int breakDepth = blockDepth;

            Emit(0x02, 0x40);
            blockDepth++;

            int loopDepth = blockDepth;

            Emit(0x03, 0x40);
            blockDepth++;

            if (loopss.Condition != null)
            {
                CompileExpression(loopss.Condition, "i32");
                Emit(0x45);
                Emit(0x0d);
                Emit(Uleb(blockDepth - breakDepth - 1));
            }

            int continueDepth = blockDepth;

            Emit(0x02, 0x40);
            blockDepth++;

            loops.Add(new Loop
            {
                BreakDepth = breakDepth,
                ContinueDepth = continueDepth
            });

            CompileStatement(loopss.Body);

            loops.RemoveAt(loops.Count - 1);

            blockDepth--;
            Emit(0x0b);

            if (loopss.Step != null)
                CompileStatement(loopss.Step);

            Emit(0x0c);
            Emit(Uleb(blockDepth - loopDepth - 1));

            blockDepth--;
            Emit(0x0b);

            blockDepth--;
            Emit(0x0b);
        }
        else if (stmt is BreakStmt)
        {
            if (loops.Count == 0)
                throw new Exception("break outside loop");

            int depth = blockDepth -
                loops[loops.Count - 1].BreakDepth - 1;

            Emit(0x0c);
            Emit(Uleb(depth));
        }
        else if (stmt is ContinueStmt)
        {
            if (loops.Count == 0)
                throw new Exception("continue outside loop");

            int depth = blockDepth -
                loops[loops.Count - 1].ContinueDepth - 1;

            Emit(0x0c);
            Emit(Uleb(depth));
        }
    }

    byte[] BuildModule(List<Function> parsed)
    {
        var module = new List<byte>
        {
            0x00, 0x61, 0x73, 0x6d,
            0x01, 0x00, 0x00, 0x00
        };

        // Type section
        var typePayload = new List<byte>();
        typePayload.AddRange(Uleb(types.Count));

        foreach (WasmType t in types)
        {
            typePayload.Add(0x60);
            typePayload.AddRange(Uleb(t.Parameters.Count));

            foreach (string p in t.Parameters)
                typePayload.Add(TypeByte(p));

            if (t.Result == "void")
            {
                typePayload.Add(0x00);
            }
            else
            {
                typePayload.Add(0x01);
                typePayload.Add(TypeByte(t.Result));
            }
        }

        module.AddRange(Section(1, typePayload.ToArray()));

        // Import section
        var imports = new List<byte>();
        imports.AddRange(Uleb(3));

        AddImport(imports, "print_i32", 0);
        AddImport(imports, "print_f64", 1);
        AddImport(imports, "print_str", 2);

        module.AddRange(Section(2, imports.ToArray()));

        // Function section
        var functionSection = new List<byte>();
        functionSection.AddRange(Uleb(parsed.Count));

        foreach (Function f in parsed)
        {
            int index = GetTypeIndex(
                f.Parameters.Select(p => p.Type),
                f.ReturnType);

            functionSection.AddRange(Uleb(index));
        }

        module.AddRange(Section(3, functionSection.ToArray()));

        // Memory section
        module.AddRange(Section(5,
            new byte[] { 0x01, 0x00, 0x01 }));

        // Export section
        var exports = new List<byte>();
        exports.AddRange(Uleb(parsed.Count + 1));

        exports.AddRange(Utf8("memory"));
        exports.Add(0x02);
        exports.Add(0x00);

        for (int i = 0; i < parsed.Count; i++)
        {
            exports.AddRange(Utf8(parsed[i].Name));
            exports.Add(0x00);
            exports.AddRange(Uleb(i + 3));
        }

        module.AddRange(Section(7, exports.ToArray()));

        // Code section
        var codeSection = new List<byte>();
        codeSection.AddRange(Uleb(bodies.Count));

        foreach (byte[] body in bodies)
            codeSection.AddRange(body);

        module.AddRange(Section(10, codeSection.ToArray()));

        // Data section
        if (strings.Count > 0)
        {
            var data = new List<byte>();
            data.AddRange(Uleb(strings.Count));

            foreach (StringData s in strings)
            {
                data.Add(0x00);
                data.Add(0x41);
                data.AddRange(Sleb(s.Pointer));
                data.Add(0x0b);

                data.AddRange(Uleb(s.Bytes.Length));
                data.AddRange(s.Bytes);
            }

            module.AddRange(Section(11, data.ToArray()));
        }

        return module.ToArray();
    }

    void AddImport(List<byte> imports, string name, int typeIndex)
    {
        imports.AddRange(Utf8("env"));
        imports.AddRange(Utf8(name));
        imports.Add(0x00);
        imports.AddRange(Uleb(typeIndex));
    }
}
