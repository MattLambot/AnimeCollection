using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MongoDB.Driver;
using AnimeCollection.Models;

namespace AnimeCollection.Services;

/// <summary>
/// Service dedie a la gestion des comptes utilisateurs dans MongoDB.
/// Gere gracieusement le cas ou MongoDB est indisponible.
/// Seed automatique du compte Matt au premier lancement.
/// </summary>
public class UserService
{
    private IMongoCollection<User>? _users;
    private bool _isConnected;

    public bool IsConnected => _isConnected;

    public async Task InitializeAsync()
    {
        try
        {
            var settings = MongoClientSettings.FromConnectionString(
                "mongodb://student:IAmTh3B3st@localhost:5003");
            settings.ConnectTimeout = TimeSpan.FromSeconds(5);
            settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);

            var client = new MongoClient(settings);
            var database = client.GetDatabase("AnimeCollectionDb");
            _users = database.GetCollection<User>("users");

            // Test la connexion
            await _users.CountDocumentsAsync(_ => true);
            _isConnected = true;

            // Seed du compte par defaut
            await SeedDefaultUserAsync();
        }
        catch
        {
            _isConnected = false;
            _users = null;
        }
    }

    /// <summary>Cree le compte Matt par defaut s'il n'existe pas.</summary>
    private async Task SeedDefaultUserAsync()
    {
        if (_users == null) return;

        var existing = await _users.Find(u => u.Username == "Matt").FirstOrDefaultAsync();
        if (existing != null) return;

        var matt = new User
        {
            Username = "Matt",
            FirstName = "Mattias",
            LastName = "Lambot",
            Email = "mattias.lambot@helb.be",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin"),
            Role = "Admin"
        };

        await _users.InsertOneAsync(matt);
    }

    public async Task<List<User>> GetAllUsersAsync()
    {
        if (_users == null) return new List<User>();
        return await _users.Find(_ => true).ToListAsync();
    }

    public async Task<User?> GetUserByUsernameAsync(string username)
    {
        if (_users == null) return null;
        return await _users.Find(u => u.Username == username).FirstOrDefaultAsync();
    }

    public async Task<bool> CreateUserAsync(string username, string password,
        string firstName, string lastName, string email, string role = "User")
    {
        if (_users == null) return false;

        var existing = await GetUserByUsernameAsync(username);
        if (existing != null) return false;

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
        return true;
    }

    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        var user = await GetUserByUsernameAsync(username);
        if (user == null) return null;
        return BCrypt.Net.BCrypt.Verify(password, user.PasswordHash) ? user : null;
    }

    public async Task<bool> DeleteUserAsync(string username)
    {
        if (_users == null) return false;
        var result = await _users.DeleteOneAsync(u => u.Username == username);
        return result.DeletedCount > 0;
    }

    public async Task<bool> UpdateUserAsync(User user)
    {
        if (_users == null) return false;
        var filter = Builders<User>.Filter.Eq(u => u.Username, user.Username);
        var update = Builders<User>.Update
            .Set(u => u.FirstName, user.FirstName)
            .Set(u => u.LastName, user.LastName)
            .Set(u => u.Email, user.Email)
            .Set(u => u.Role, user.Role);
        var result = await _users.UpdateOneAsync(filter, update);
        return result.ModifiedCount > 0;
    }
}
