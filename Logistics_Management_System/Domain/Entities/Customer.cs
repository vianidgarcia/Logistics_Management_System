namespace Logistics_Management_System.Domain.Entities;

public sealed class Customer
{
    public int Id { get; }
    public string FullName { get; set; }
    public string Address { get; set; }
    public string PostalCode { get; set; }
    public string Email { get; set; }
    public Customer(int id, string fullName, string address, string postalCode, string email)
    {
        Id = id;
        FullName = fullName;
        Address = address;
        PostalCode = postalCode;
        Email = email;
    }
    public override string ToString() => $"[{Id}] {FullName} — {PostalCode}";
}
