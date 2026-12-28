namespace NodaMoney.Tests.Serialization;

[Serializable]
public class NullableFastMoneyOrder
{
    public int Id { get; set; }
    public FastMoney? Total { get; set; }
    public string Name { get; set; }
}
