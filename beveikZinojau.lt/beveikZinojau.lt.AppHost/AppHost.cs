var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("beveikzinojau-lt", "../beveikZinojau.lt.csproj");

builder.Build().Run();
