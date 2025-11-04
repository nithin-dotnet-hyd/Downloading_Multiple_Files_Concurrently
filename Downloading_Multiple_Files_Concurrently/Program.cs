using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        // Put real URLs here
        var urls = new List<string>
        {
            "https://picsum.photos/500/300", // jpg url
            "https://www.w3.org/WAI/ER/tests/xhtml/testfiles/resources/pdf/dummy.pdf", // pdf url
            "https://jsonplaceholder.typicode.com/posts", // json url
            
        };

        // Output folder
        var outDir = Path.Combine(Environment.CurrentDirectory, "downloads");
        Directory.CreateDirectory(outDir);

        using var http = new HttpClient(); // reuse a single HttpClient
        var sw = Stopwatch.StartNew();

        // Unlimited parallelism
        var downloadTasks = new List<Task>();
        foreach (var url in urls)
        {
            downloadTasks.Add(DownloadToFileAsync(http, url, outDir));
        }

        await Task.WhenAll(downloadTasks);

        // Bounded concurrency
        // await DownloadWithConcurrencyLimit(http, urls, outDir, maxConcurrency: 4);

        sw.Stop();
        Console.WriteLine($"All downloads finished. Total time: {sw.Elapsed.TotalSeconds:F2}s");
    }

    static async Task DownloadToFileAsync(HttpClient http, string url, string outDir)
    {
        try
        {
            using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            var fileName = Path.GetFileName(new Uri(url).LocalPath);
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = Guid.NewGuid().ToString();

            var outPath = Path.Combine(outDir, fileName);

            await using var contentStream = await resp.Content.ReadAsStreamAsync();
            await using var fileStream = File.Create(outPath);
            await contentStream.CopyToAsync(fileStream);

            Console.WriteLine($"Downloaded {url} -> {outPath}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to download {url}: {ex.Message}");
        }
    }

    // Optional: bounded concurrency version
    static async Task DownloadWithConcurrencyLimit(HttpClient http, IEnumerable<string> urls, string outDir, int maxConcurrency)
    {
        var sem = new SemaphoreSlim(maxConcurrency);
        var tasks = new List<Task>();

        foreach (var url in urls)
        {
            await sem.WaitAsync();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await DownloadToFileAsync(http, url, outDir);
                }
                finally
                {
                    sem.Release();
                }
            }));
        }

        await Task.WhenAll(tasks);
    }
}
