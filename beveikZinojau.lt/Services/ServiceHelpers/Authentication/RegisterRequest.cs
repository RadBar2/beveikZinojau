using System;
using System.Collections.Generic;
using System.Text;

namespace beveikZinojau.lt.Services.ServiceHelpers.Authentication;

public record RegisterRequest(string Username, string Email, string Password);
