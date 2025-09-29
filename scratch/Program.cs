using System;
using System.Linq;
using System.Reflection;
using OpenAI;
using OpenAI.Chat;

Console.WriteLine("Listing OpenAI types...");

var assembly = typeof(OpenAIClient).Assembly;
var chatTypes = assembly.GetTypes()
	.Where(t => t.Namespace is not null && t.Namespace.Contains("Chat", StringComparison.Ordinal))
	.OrderBy(t => t.FullName)
	.Take(50)
	.ToList();

foreach (var type in chatTypes)
{
	Console.WriteLine(type.FullName);
}

Console.WriteLine();
Console.WriteLine("ChatCompletion properties:");
foreach (var property in typeof(ChatCompletion).GetProperties())
{
	Console.WriteLine($"- {property.Name} ({property.PropertyType.FullName})");
}

Console.WriteLine();
Console.WriteLine("ChatMessageContent properties:");
foreach (var property in typeof(ChatMessageContent).GetProperties())
{
	Console.WriteLine($"- {property.Name} ({property.PropertyType.FullName})");
}

Console.WriteLine();
Console.WriteLine("ChatMessageContentPart derived types:");
var partTypes = typeof(ChatMessageContentPart).Assembly.GetTypes()
	.Where(t => t.IsSubclassOf(typeof(ChatMessageContentPart)))
	.OrderBy(t => t.FullName);

foreach (var type in partTypes)
{
	Console.WriteLine(type.FullName);
	foreach (var property in type.GetProperties())
	{
		Console.WriteLine($"  - {property.Name} ({property.PropertyType.FullName})");
	}
}

Console.WriteLine();
Console.WriteLine("ChatMessageContentPart properties:");
foreach (var property in typeof(ChatMessageContentPart).GetProperties())
{
	Console.WriteLine($"- {property.Name} ({property.PropertyType.FullName})");
}

Console.WriteLine();
Console.WriteLine("ChatCompletionOptions properties:");
foreach (var property in typeof(ChatCompletionOptions).GetProperties())
{
	Console.WriteLine($"- {property.Name} ({property.PropertyType.FullName})");
}

Console.WriteLine();
Console.WriteLine("ChatClient methods:");
foreach (var method in typeof(ChatClient).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
{
	Console.WriteLine(method.ToString());
}

Console.WriteLine();
Console.WriteLine("ChatMessage derived types:");
var messageTypes = typeof(ChatMessage).Assembly.GetTypes()
	.Where(t => t.IsSubclassOf(typeof(ChatMessage)))
	.OrderBy(t => t.FullName);

foreach (var type in messageTypes)
{
	Console.WriteLine(type.FullName);
}
