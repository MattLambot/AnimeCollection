using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Driver;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

// Acces MongoDB pour les users. _users is null si connexion echoue
public class UserService
{
    private const string ConnectionString =
        "mongodb://Meeeee:IAmTheBest@185.157.245.38:443/?tls=true&tlsAllowInvalidCertificates=true&authSource=admin";
    private const string DatabaseName = "AnimeCollectionDb";
    private const string CollectionName = "users";

    private IMongoCollection<User>? _users;

    public bool IsConnected { get; private set; }
    public string? LastError { get; private set; }

    public async Task<bool> InitializeAsync()
    {
        try
        {
            var settings = MongoClientSettings.FromConnectionString(ConnectionString);
            settings.ConnectTimeout = TimeSpan.FromSeconds(5);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
            settings.SocketTimeout = TimeSpan.FromSeconds(5);

            var client = new MongoClient(settings);
            var db = client.GetDatabase(DatabaseName);
            var collection = db.GetCollection<User>(CollectionName);

            _ = await collection.CountDocumentsAsync(_ => true);

            _users = collection;
            IsConnected = true;
            LastError = null;

            await SeedDefaultAccountAsync();
            return true;
        }
        catch (Exception ex)
        {
            _users = null;
            IsConnected = false;
            LastError = ex.Message;
            return false;
        }
    }

    private async Task SeedDefaultAccountAsync()
    {
        if (_users is null) return;

        var existing = await _users.Find(u => u.Username == "Matt").FirstOrDefaultAsync();
        if (existing is not null) return;

        var seed = new User
        {
            Username = "Matt",
            FirstName = "Mattias",
            LastName = "Lambot",
            Email = "mattias.lambot@helb.be",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin"),
            Role = "Admin"
        };

        await _users.InsertOneAsync(seed);
    }

    public async Task<List<User>> GetAllAsync()
    {
        if (_users is null) return new List<User>();
        try { return await _users.Find(_ => true).ToListAsync(); }
        catch { return new List<User>(); }
    }

    public async Task<User?> FindByUsernameAsync(string username)
    {
        if (_users is null) return null;
        try { return await _users.Find(u => u.Username == username).FirstOrDefaultAsync(); }
        catch { return null; }
    }

    public sealed class CreateResult
    {
        public bool Success { get; init; }
        public string? ErrorMessage { get; init; }
    }

    public async Task<CreateResult> CreateAsync(
        string username, string password,
        string firstName, string lastName,
        string email, string role = "User")
    {
        if (_users is null)
            return new CreateResult { ErrorMessage = "MongoDB indisponible" };

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return new CreateResult { ErrorMessage = "Identifiant ou mot de passe vide" };

        try
        {
            var clash = await FindByUsernameAsync(username);
            if (clash is not null)
                return new CreateResult { ErrorMessage = "Cet identifiant existe deja" };

            var user = new User
            {
                Username = username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                Role = role
            };
            await _users.InsertOneAsync(user);
            return new CreateResult { Success = true };
        }
        catch (Exception ex)
        {
            return new CreateResult { ErrorMessage = ex.Message };
        }
    }

    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        var user = await FindByUsernameAsync(username);
        if (user is null) return null;
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, user.PasswordHash) ? user : null;
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> UpdateAsync(
        string username, string firstName, string lastName,
        string email, string role, string? newPassword = null)
    {
        if (_users is null) return false;
        try
        {
            var update = Builders<User>.Update
                .Set(u => u.FirstName, firstName)
                .Set(u => u.LastName, lastName)
                .Set(u => u.Email, email)
                .Set(u => u.Role, role);

            if (!string.IsNullOrWhiteSpace(newPassword))
                update = update.Set(u => u.PasswordHash, BCrypt.Net.BCrypt.HashPassword(newPassword));

            var result = await _users.UpdateOneAsync(u => u.Username == username, update);
            return result.MatchedCount > 0;
        }
        catch { return false; }
    }

    public async Task<bool> DeleteAsync(string username)
    {
        if (_users is null) return false;
        try
        {
            var result = await _users.DeleteOneAsync(u => u.Username == username);
            return result.DeletedCount > 0;
        }
        catch { return false; }
    }
}
