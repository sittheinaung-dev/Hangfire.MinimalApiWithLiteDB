using CronExpressionDescriptor;
using Hangfire;
using Hangfire.LiteDB;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
// Add Hangfire services.
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_170)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseLiteDbStorage("hangfire.db")); 

// Add the processing server as IHostedService
//builder.Services.AddHangfireServer(serverOptions =>
//{
//    serverOptions.ServerName = "Hangfire.MinimalAPI.MainServer";
//});

builder.Services.AddTransient<IJobService, JobService>();
builder.Services.AddSingleton<HangfireManager>();


var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHangfireDashboard("/hangfire");

// API Endpoints
app.MapPost("/jobs/create", (IJobService jobService, [FromBody] JobRequest request) =>
{
    RecurringJob.AddOrUpdate(request.JobId, () => jobService.ExecuteJob(request.Message), request.CronExpression);
    return Results.Created($"/jobs/{request.JobId}", null);
});

app.MapGet("/jobs", () =>
{
    using var connection = JobStorage.Current.GetConnection();
    var recurringJobs = connection.GetRecurringJobs();
    var result = recurringJobs.Select(job => new
    {
        job.Id,
        job.Cron,
        job.NextExecution,
        job.LastExecution,
        job.Queue
    });
    return Results.Ok(result);
});

app.MapPut("/jobs/update", (IJobService jobService, [FromBody] JobRequest request) =>
{
    RecurringJob.AddOrUpdate(request.JobId, () => jobService.ExecuteJob(request.Message), request.CronExpression);
    return Results.Ok($"Job '{request.JobId}' has been updated.");
});

app.MapDelete("/jobs/delete/{jobId}", (string jobId) =>
{
    RecurringJob.RemoveIfExists(jobId);
    return Results.Ok($"Job '{jobId}' has been deleted.");
});

app.MapPost("/jobs/stop-all", (HangfireManager hangfireManager) =>
{
    hangfireManager.StopServer();
    return Results.Ok("All Hangfire services stopped.");
    //JobControl.IsEnabled = false;
    //return Results.Ok("Jobs paused");
});

app.MapPost("/jobs/restart-all", (HangfireManager hangfireManager) =>
{
    hangfireManager.StartServer();
    return Results.Ok("All Hangfire services restarted.");
    //JobControl.IsEnabled = true;
    //return Results.Ok("Jobs resumed");
});

app.MapGet("/jobs/test-cron", (string cronExpression) =>
{
    try
    {
        var description = ExpressionDescriptor.GetDescription(cronExpression, new Options() { Use24HourTimeFormat = true, Locale = "my" });
        return Results.Ok(new { CronExpression = cronExpression, Description = description });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(ex.Message);
    }
});

app.Run();

// DTO for API request
public class JobRequest
{
    public string JobId { get; set; }
    public string Message { get; set; }
    public string CronExpression { get; set; }
}

// Simple job service
public interface IJobService
{
    void ExecuteJob(string message);
}

public class JobService : IJobService
{
    public void ExecuteJob(string message)
    {
        //if (!JobControl.IsEnabled) return;
        Console.WriteLine($"Executing job: {message} at {DateTime.Now}");
    }
}
//public static class JobControl
//{
//    public static bool IsEnabled = true;
//}


// Hangfire Server Manager
public class HangfireManager : IDisposable
{
    //private IServiceProvider _serviceProvider;
    //private IHostedService _hangfireServer;
    //private bool _isServerRunning = false;

    private BackgroundJobServer _server;

    //public HangfireManager(IServiceProvider serviceProvider)
    //{
    //    _serviceProvider = serviceProvider;
    //    _hangfireServer = _serviceProvider.GetRequiredService<IHostedService>();
    //}

    public void StartServer()
    {
        //if (!_isServerRunning)
        //{
        //    _hangfireServer = _serviceProvider.GetRequiredService<IHostedService>();
        //    _hangfireServer.StartAsync(CancellationToken.None);
        //    _isServerRunning = true;
        //}
        if (_server == null)
        {
            _server = new BackgroundJobServer(new BackgroundJobServerOptions
            {
                ServerName = "ManualServer"
            });

            Console.WriteLine("Hangfire Server STARTED");
        }
    }

    public async Task StopServer()
    {
        //if (_isServerRunning && _hangfireServer != null)
        //{
        //    _hangfireServer.StopAsync(CancellationToken.None);
        //    _isServerRunning = false;
        //}
        if (_server != null)
        {
            _server.Dispose(); //  THIS ACTUALLY STOPS IT
            _server = null;

            Console.WriteLine("Hangfire Server STOPPED");
        }
    }

    public void Dispose()
    {
        StopServer();
    }
}
