using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using System.Threading;
using UserManagementAPI.Models;

namespace UserManagementAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private static readonly ConcurrentDictionary<int, User> Users = new();
    private static readonly ConcurrentDictionary<string, int> EmailToUserId = new(StringComparer.OrdinalIgnoreCase);
    private static int _nextId = 2;

    static UsersController()
    {
        var initialUsers = new[]
        {
            new User
            {
                Id = 1,
                FirstName = "Anna",
                LastName = "Smirnova",
                Email = "anna.smirnova@techhive.local",
                Department = "HR"
            },
            new User
            {
                Id = 2,
                FirstName = "Denis",
                LastName = "Petrov",
                Email = "denis.petrov@techhive.local",
                Department = "IT"
            }
        };

        foreach (var user in initialUsers)
        {
            Users[user.Id] = user;
            EmailToUserId[user.Email] = user.Id;
        }
    }

    [HttpGet]
    public ActionResult<IEnumerable<User>> GetUsers([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        if (page <= 0 || pageSize <= 0 || pageSize > 200)
        {
            return BadRequest(new { message = "page must be > 0 and pageSize must be between 1 and 200." });
        }

        var users = Users.Values
            .OrderBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Ok(users);
    }

    [HttpGet("{id:int}")]
    public ActionResult<User> GetUserById(int id)
    {
        if (id <= 0)
        {
            return BadRequest(new { message = "User ID must be greater than zero." });
        }

        if (!Users.TryGetValue(id, out var user))
        {
            return NotFound(new { message = $"User with ID {id} was not found." });
        }

        return Ok(user);
    }

    [HttpPost]
    public ActionResult<User> CreateUser([FromBody] UserUpsertRequest request)
    {
        var normalizedEmail = request.Email.Trim();
        if (EmailToUserId.ContainsKey(normalizedEmail))
        {
            return Conflict(new { message = "A user with this email already exists." });
        }

        var id = Interlocked.Increment(ref _nextId);
        var user = new User
        {
            Id = id,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = normalizedEmail,
            Department = request.Department.Trim()
        };

        if (!EmailToUserId.TryAdd(user.Email, id))
        {
            return Conflict(new { message = "A user with this email already exists." });
        }

        if (!Users.TryAdd(id, user))
        {
            EmailToUserId.TryRemove(user.Email, out _);
            throw new InvalidOperationException("Could not save user.");
        }

        return CreatedAtAction(nameof(GetUserById), new { id = user.Id }, user);
    }

    [HttpPut("{id:int}")]
    public ActionResult<User> UpdateUser(int id, [FromBody] UserUpsertRequest request)
    {
        if (id <= 0)
        {
            return BadRequest(new { message = "User ID must be greater than zero." });
        }

        if (!Users.TryGetValue(id, out var existingUser))
        {
            return NotFound(new { message = $"User with ID {id} was not found." });
        }

        var newEmail = request.Email.Trim();
        if (EmailToUserId.TryGetValue(newEmail, out var existingId) && existingId != id)
        {
            return Conflict(new { message = "A user with this email already exists." });
        }

        var oldEmail = existingUser.Email;

        var updatedUser = new User
        {
            Id = id,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = newEmail,
            Department = request.Department.Trim()
        };

        Users[id] = updatedUser;

        if (!string.Equals(oldEmail, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            EmailToUserId.TryRemove(oldEmail, out _);
            EmailToUserId[newEmail] = id;
        }

        return Ok(updatedUser);
    }

    [HttpDelete("{id:int}")]
    public IActionResult DeleteUser(int id)
    {
        if (id <= 0)
        {
            return BadRequest(new { message = "User ID must be greater than zero." });
        }

        if (!Users.TryRemove(id, out var user))
        {
            return NotFound(new { message = $"User with ID {id} was not found." });
        }

        EmailToUserId.TryRemove(user.Email, out _);
        return NoContent();
    }

    [HttpGet("simulate-error")]
    public IActionResult SimulateError()
    {
        throw new InvalidOperationException("Simulated endpoint failure.");
    }
}
