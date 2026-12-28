namespace NodaMoney.Tests.Serialization;

[Serializable]
public class FastMoneyOrder
{
    public int Id { get; set; }
    public FastMoney Total { get; set; }
    public string Name { get; set; }
}
