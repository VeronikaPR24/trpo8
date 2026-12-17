using System;
using System.Collections.Generic;

namespace практика_8.Models;

public partial class RevokedToken
{
    public int Id { get; set; }

    public string Jti { get; set; } = null!;

    public DateTime ExpireAt { get; set; }
}
