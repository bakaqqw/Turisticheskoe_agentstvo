namespace TravelAgency.Models;

public sealed record Employee(long Id, string Username, string FullName, string Role, string PasswordHash, bool IsActive);
public sealed record Client(long Id, string LastName, string FirstName, string Patronymic, string Phone, string Email, string Comments);
public sealed record LoginInput(string? Username, string? Password);
