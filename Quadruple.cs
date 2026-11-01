class Quadruple
{
    public string op;
    public string arg1;
    public string arg2;
    public string result;

    public Quadruple(string _op, string _arg1, string _arg2, string _result)
    {
        this.op = _op;
        this.arg1 = _arg1;
        this.arg2 = _arg2;
        this.result = _result;
    }

    override public string ToString()
    {
        return $"({op}, {arg1}, {arg2}, {result})";
    }
}
