using System.Globalization;
using System.Text;

static class CodeGenerator8086
{
    public static string Generate(
        List<Quadruple> quads,
        Dictionary<string, (bool isWhole, int declLine)> symbols,
        Dictionary<string, string> tempTypes)
    {
        Dictionary<string, string> strToMsg = [];
        List<(string label, string inner)> strings = [];
        foreach (Quadruple q in quads)
        {
            if (q.op == "WRITE" && IsStringLiteral(q.arg1) && !strToMsg.ContainsKey(q.arg1))
            {
                string label = $"msg{strings.Count + 1}";
                strToMsg[q.arg1] = label;
                strings.Add((label, q.arg1.Substring(1, q.arg1.Length - 2)));
            }
        }

        List<string> temps = tempTypes.Keys
            .OrderBy(t => int.TryParse(t.Substring(1), out int n) ? n : int.MaxValue)
            .ToList();
        // Temporales que aparecen en cuadruplos pero no estan en tempTypes (defensivo).
        foreach (Quadruple q in quads)
        {
            foreach (string s in new[] { q.arg1, q.arg2, q.result })
            {
                if (s.Length > 1 && s[0] == 't' && s.Substring(1).All(char.IsDigit)
                    && !tempTypes.ContainsKey(s) && !temps.Contains(s))
                    temps.Add(s);
            }
        }

        StringBuilder sb = new();
        sb.AppendLine("; ============================================================");
        sb.AppendLine("; NanoRB -> Intel 8086 (modo real, modelo SMALL, .EXE)");
        sb.AppendLine("; Sintaxis Intel: instruccion destino, fuente. EMU8086.");
        sb.AppendLine("; Enteros: 16 bits con signo (-32768..32767).");
        sb.AppendLine("; Reales: punto fijo con un decimal (valor*10 en entero 16 bits).");
        sb.AppendLine("; Comparacion -> temporal 0 (falso) / 1 (verdadero).");
        sb.AppendLine("; print escribe un elemento + salto de linea (CRLF).");
        sb.AppendLine("; ============================================================");
        sb.AppendLine(".MODEL SMALL");
        sb.AppendLine(".STACK 100h");
        sb.AppendLine(".DATA");
        sb.AppendLine("  ; --- variables: v_nombre DW 0 ---");
        foreach (var kv in symbols)
            sb.AppendLine($"  v_{kv.Key} DW 0 ; {(kv.Value.isWhole ? "whole" : "dec")} {kv.Key}");
        sb.AppendLine("  ; --- temporales: tN DW 0 ---");
        foreach (string t in temps)
        {
            string kind = tempTypes.TryGetValue(t, out string? k) ? k.ToLower() : "whole?";
            sb.AppendLine($"  {t} DW 0 ; {kind}");
        }
        sb.AppendLine("  ; --- cadenas: msgN DB \"texto$\" (terminador DOS) ---");
        foreach ((string label, string inner) in strings)
        {
            string safe = inner.Replace("\"", "'");
            sb.AppendLine($"  {label} DB \"{safe}$\"");
        }

        sb.AppendLine(".CODE");
        sb.AppendLine("MAIN PROC");
        sb.AppendLine("  MOV AX, @DATA");
        sb.AppendLine("  MOV DS, AX");

        int cmpCount = 0;
        for (int i = 0; i < quads.Count; i++)
        {
            Quadruple q = quads[i];
            sb.AppendLine($"  ; [{i}] ({q.op}, {q.arg1}, {q.arg2}, {q.result})");
            switch (q.op)
            {
                case "START":
                    sb.AppendLine("  ; inicio del programa (DS ya inicializado)");
                    break;
                case "END":
                    sb.AppendLine("  MOV AH, 4Ch");
                    sb.AppendLine("  INT 21h");
                    break;
                case "DECLARE":
                    sb.AppendLine($"  ; declara {q.result} ({q.arg1}) -> v_{q.result} en .DATA");
                    break;
                case "=":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "WHOLE2DEC":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine("  MOV BX, 10");
                    sb.AppendLine("  IMUL BX ; AX = whole*10 (a punto fijo)");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "+":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine($"  ADD AX, {SrcOperand(q.arg2)} ; suma (vale para whole y dec)");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "-":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine($"  SUB AX, {SrcOperand(q.arg2)} ; resta (vale para whole y dec)");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "*":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine($"  MOV BX, {SrcOperand(q.arg2)}");
                    sb.AppendLine("  IMUL BX ; DX:AX = op1*op2");
                    if (IsDecOperand(q.result, symbols, tempTypes))
                    {
                        sb.AppendLine("  MOV BX, 10");
                        sb.AppendLine("  IDIV BX ; (a*10*b*10)/10 -> (a*b)*10");
                    }
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "/":
                    if (IsDecOperand(q.result, symbols, tempTypes))
                    {
                        sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                        sb.AppendLine("  MOV BX, 10");
                        sb.AppendLine("  IMUL BX ; AX = dividendo*10 (a*10*10)");
                        sb.AppendLine($"  MOV BX, {SrcOperand(q.arg2)}");
                        sb.AppendLine("  IDIV BX ; AX = (a*10*10)/(b*10)");
                        sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    }
                    else
                    {
                        sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                        sb.AppendLine("  CWD ; extiende signo AX -> DX:AX");
                        sb.AppendLine($"  MOV BX, {SrcOperand(q.arg2)}");
                        sb.AppendLine("  IDIV BX ; AX = cociente");
                        sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    }
                    break;
                case "==":
                case "!=":
                case "<":
                case "<=":
                case ">":
                case ">=":
                    cmpCount++;
                    string jmp = q.op switch
                    {
                        "==" => "JE",
                        "!=" => "JNE",
                        "<" => "JL",
                        "<=" => "JLE",
                        ">" => "JG",
                        _ => "JGE",
                    };
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)}");
                    sb.AppendLine($"  CMP AX, {SrcOperand(q.arg2)} ; comparacion con signo");
                    sb.AppendLine($"  {jmp} CMP_T{cmpCount}");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, 0 ; falso");
                    sb.AppendLine($"  JMP CMP_E{cmpCount}");
                    sb.AppendLine($"CMP_T{cmpCount}:");
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, 1 ; verdadero");
                    sb.AppendLine($"CMP_E{cmpCount}:");
                    break;
                case "IF_FALSE":
                    sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)} ; 0=falso, 1=verdadero");
                    sb.AppendLine("  CMP AX, 0");
                    sb.AppendLine($"  JE {q.result}");
                    break;
                case "GOTO":
                    sb.AppendLine($"  JMP {q.result}");
                    break;
                case "LABEL":
                    sb.AppendLine($"{q.result}:");
                    break;
                case "READ":
                    if (symbols.TryGetValue(q.result, out var info) && !info.isWhole)
                    {
                        sb.AppendLine($"  ; READ dec {q.result}");
                        sb.AppendLine("  CALL READ_DEC ; AX = valor*10");
                    }
                    else
                    {
                        sb.AppendLine($"  ; READ whole {q.result}");
                        sb.AppendLine("  CALL READ_INT ; AX = entero");
                    }
                    sb.AppendLine($"  MOV {DstOperand(q.result)}, AX");
                    break;
                case "WRITE":
                    if (IsStringLiteral(q.arg1))
                    {
                        string msg = strToMsg[q.arg1];
                        sb.AppendLine($"  LEA DX, {msg} ; cadena");
                        sb.AppendLine("  MOV AH, 09h");
                        sb.AppendLine("  INT 21h");
                        sb.AppendLine("  CALL NEWLINE");
                    }
                    else if (IsDecOperand(q.arg1, symbols, tempTypes))
                    {
                        sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)} ; dec (punto fijo x10)");
                        sb.AppendLine("  CALL PRINT_DEC");
                        sb.AppendLine("  CALL NEWLINE");
                    }
                    else
                    {
                        sb.AppendLine($"  MOV AX, {SrcOperand(q.arg1)} ; whole");
                        sb.AppendLine("  CALL PRINT_INT");
                        sb.AppendLine("  CALL NEWLINE");
                    }
                    break;
                default:
                    sb.AppendLine($"  ; OP no soportado: {q.op}");
                    break;
            }
        }

        sb.AppendLine("MAIN ENDP");
        sb.Append(Library());
        sb.AppendLine("END MAIN");
        return sb.ToString();
    }

    static bool IsStringLiteral(string s) =>
        s.Length >= 2 && s.StartsWith('"') && s.EndsWith('"');

    static bool IsDecOperand(string s,
        Dictionary<string, (bool isWhole, int declLine)> symbols,
        Dictionary<string, string> tempTypes)
    {
        if (IsStringLiteral(s) || s == "-" || s == "")
            return false;
        if (s.Contains('.'))
            return true;
        if (symbols.TryGetValue(s, out var info))
            return !info.isWhole;
        if (tempTypes.TryGetValue(s, out string? k))
            return k == "Dec";
        return false;
    }

    static string SrcOperand(string s)
    {
        if (s.Contains('.'))
            return RealToScaled(s).ToString(CultureInfo.InvariantCulture);
        if (s.Length > 0 && s[0] == 't' && s.Substring(1).All(char.IsDigit))
            return s;
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            return s;
        return $"v_{s}";
    }

    static string DstOperand(string s)
    {
        if (s.Length > 0 && s[0] == 't' && s.Substring(1).All(char.IsDigit))
            return s;
        return $"v_{s}";
    }

    static int RealToScaled(string lexeme)
    {
        double v = double.Parse(lexeme, CultureInfo.InvariantCulture);
        double scaled = Math.Round(v * 10.0, MidpointRounding.AwayFromZero);
        if (scaled < -32768 || scaled > 32767)
            scaled = Math.Max(-32768, Math.Min(32767, scaled));
        return (int)scaled;
    }

    static string Library() => """
      ; ============================================================
      ; Biblioteca de apoyo (INT 21h de DOS)
      ; NEWLINE: imprime CRLF. Preserva registros.
      ; PRINT_INT: AX = entero con signo, lo imprime. Preserva registros.
      ; PRINT_DEC: AX = real en punto fijo (valor*10), imprime "d.d". Preserva.
      ; READ_INT: lee entero con signo hasta ENTER, devuelve en AX.
      ; READ_DEC: lee real con un decimal hasta ENTER, devuelve AX = valor*10.
      ; ============================================================
      NEWLINE PROC
        PUSH AX
        PUSH DX
        MOV DL, 13
        MOV AH, 02h
        INT 21h
        MOV DL, 10
        MOV AH, 02h
        INT 21h
        POP DX
        POP AX
        RET
      NEWLINE ENDP

      PRINT_INT PROC
        PUSH AX
        PUSH BX
        PUSH CX
        PUSH DX
        CMP AX, 0
        JGE PI_POS
        PUSH AX
        MOV DL, '-'
        MOV AH, 02h
        INT 21h
        POP AX
        NEG AX
      PI_POS:
        CMP AX, 0
        JNE PI_CONV
        MOV DL, '0'
        MOV AH, 02h
        INT 21h
        JMP PI_END
      PI_CONV:
        XOR CX, CX
        MOV BX, 10
      PI_L1:
        XOR DX, DX
        DIV BX
        PUSH DX
        INC CX
        CMP AX, 0
        JNE PI_L1
      PI_L2:
        POP DX
        ADD DL, '0'
        MOV AH, 02h
        INT 21h
        LOOP PI_L2
      PI_END:
        POP DX
        POP CX
        POP BX
        POP AX
        RET
      PRINT_INT ENDP

      PRINT_DEC PROC
        PUSH AX
        PUSH BX
        PUSH DX
        CMP AX, 0
        JGE PD_POS
        PUSH AX
        MOV DL, '-'
        MOV AH, 02h
        INT 21h
        POP AX
        NEG AX
      PD_POS:
        MOV BX, 10
        XOR DX, DX
        DIV BX ; AX = parte entera, DX = decimal (AX >= 0)
        PUSH DX ; guarda decimal
        CALL PRINT_INT ; imprime parte entera (preserva AX)
        MOV DL, '.'
        MOV AH, 02h
        INT 21h
        POP DX ; recupera decimal
        ADD DL, '0'
        MOV AH, 02h
        INT 21h
        POP DX
        POP BX
        POP AX
        RET
      PRINT_DEC ENDP

      READ_INT PROC
        PUSH BX
        PUSH CX
        PUSH DX
        XOR BX, BX ; acumulador (magnitud)
        XOR CX, CX ; 0 = positivo, 1 = negativo
        MOV AH, 01h
        INT 21h ; AL = primer caracter (con eco)
        CMP AL, 13
        JE RI_DONE
        CMP AL, '-'
        JNE RI_FIRST_DIG
        MOV CX, 1
        JMP RI_NEXT
      RI_FIRST_DIG:
        CMP AL, '0'
        JB RI_NEXT
        CMP AL, '9'
        JA RI_NEXT
        SUB AL, '0'
        XOR AH, AH
        ADD BX, AX
      RI_NEXT:
        MOV AH, 01h
        INT 21h
        CMP AL, 13
        JE RI_DONE
        CMP AL, '0'
        JB RI_NEXT
        CMP AL, '9'
        JA RI_NEXT
        SUB AL, '0'
        XOR AH, AH
        PUSH AX
        MOV AX, BX
        MOV DX, 10
        MUL DX ; DX:AX = BX*10
        MOV BX, AX
        POP AX
        ADD BX, AX
        JMP RI_NEXT
      RI_DONE:
        MOV AX, BX
        CMP CX, 1
        JNE RI_LF
        NEG AX
      RI_LF:
        PUSH AX
        MOV DL, 10 ; ENTER solo eco CR; se agrega LF
        MOV AH, 02h
        INT 21h
        POP AX
        POP DX
        POP CX
        POP BX
        RET
      READ_INT ENDP

      READ_DEC PROC
        PUSH BX
        PUSH CX
        PUSH DX
        PUSH SI
        XOR BX, BX ; parte entera (magnitud)
        XOR SI, SI ; digito decimal
        XOR CX, CX ; 0 = positivo, 1 = negativo
        MOV AH, 01h
        INT 21h
        CMP AL, 13
        JE RD_DONE
        CMP AL, '-'
        JNE RD_FIRST_CHK
        MOV CX, 1
        JMP RD_INT_NEXT
      RD_FIRST_CHK:
        CMP AL, '.'
        JE RD_FRAC_FIRST
        CMP AL, '0'
        JB RD_INT_NEXT
        CMP AL, '9'
        JA RD_INT_NEXT
        SUB AL, '0'
        XOR AH, AH
        ADD BX, AX
        JMP RD_INT_NEXT
      RD_INT_NEXT:
        MOV AH, 01h
        INT 21h
        CMP AL, 13
        JE RD_DONE
        CMP AL, '.'
        JE RD_FRAC_FIRST
        CMP AL, '0'
        JB RD_INT_NEXT
        CMP AL, '9'
        JA RD_INT_NEXT
        SUB AL, '0'
        XOR AH, AH
        PUSH AX
        MOV AX, BX
        MOV DX, 10
        MUL DX
        MOV BX, AX
        POP AX
        ADD BX, AX
        JMP RD_INT_NEXT
      RD_FRAC_FIRST:
        MOV AH, 01h
        INT 21h
        CMP AL, 13
        JE RD_DONE
        CMP AL, '0'
        JB RD_DRAIN
        CMP AL, '9'
        JA RD_DRAIN
        SUB AL, '0'
        XOR AH, AH
        MOV SI, AX ; primer decimal
        JMP RD_DRAIN_LOOP ; ignora decimales extra hasta ENTER
      RD_DRAIN:
        XOR SI, SI ; decimal invalido -> 0
      RD_DRAIN_LOOP:
        MOV AH, 01h
        INT 21h
        CMP AL, 13
        JE RD_DONE
        JMP RD_DRAIN_LOOP
      RD_DONE:
        MOV AX, BX
        MOV DX, 10
        MUL DX ; AX = entera*10
        ADD AX, SI
        CMP CX, 1
        JNE RD_LF
        NEG AX
      RD_LF:
        PUSH AX
        MOV DL, 10
        MOV AH, 02h
        INT 21h
        POP AX
        POP SI
        POP DX
        POP CX
        POP BX
        RET
      READ_DEC ENDP

      """;
}
