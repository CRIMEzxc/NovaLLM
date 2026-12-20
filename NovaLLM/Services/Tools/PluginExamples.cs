namespace Nova.Services.Tools;

/// <summary>The guide that goes into the plugins folder. The plugins themselves are in NovaLLM/Plugins.</summary>
public static class PluginExamples
{
    public const string Readme = """
        NovaLLM plugins
        ===============

        Every folder in here with a plugin.json file is a plugin. A plugin gives the model one or more tools.
        After you add or change one, open Settings > Tools and press "Reload", then switch the new tools on.
        New plugins are always off until you switch them on.

        The plugins that come with NovaLLM (Gmail, Telegram, News, Web, Notes...) are in the _examples folder.
        Install them with one click in Settings > Tools and plugins > Plugin gallery, or copy a folder up into this
        folder. Folders starting with _ are not loaded, and _examples is rewritten when NovaLLM is updated.

        Settings: a plugin can ask for values you fill in once in NovaLLM (an address, a key):
          "settings": [ { "key": "MY_TOKEN", "label": "Access token", "secret": true, "help": "Where to get it" } ]
        NovaLLM stores them encrypted, gives them to "command" tools as environment variables, and puts them
        in place of {env_MY_TOKEN} in "http" tools. "help" (text) and "os" (["windows"], ["mac"]) are optional too.

        plugin.json
        -----------
        {
          "name": "Weather",
          "description": "What it is for",
          "version": "1.0",
          "tools": [
            {
              "name": "get_weather",                 a-z, 0-9 and _ only
              "title": "Weather",                    shown in NovaLLM
              "description": "Current weather for a city. Use it when the user asks about the weather.",
              "parameters": {                        JSON Schema: what the model has to fill in
                "type": "object",
                "properties": { "city": { "type": "string", "description": "City name, for example Budapest" } },
                "required": ["city"]
              },
              "http": { "method": "GET", "url": "https://wttr.in/{city}?format=3" }
            }
          ]
        }

        A tool is either "http" or "command":

        "http":    { "method": "GET" or "POST" ..., "url": "...", "headers": { ... }, "body": "..." }
                   {name} is replaced with the value the model gave. Without "body", POST sends all values as JSON.
        "command": { "run": "python", "args": ["script.py", "{text}"], "timeout": 30 }
                   Runs in the plugin's folder. The values also arrive as JSON on standard input and in the
                   NOVA_ARGS environment variable. Whatever the program prints goes back to the model.

        {env_NAME} reads an environment variable, so secrets such as API tokens don't have to be in the file.

        Safety
        ------
        - "command" tools always ask you before they run. In the question you can choose "Always allow".
        - "http" tools ask first if the method is not GET, or if the plugin says "confirm": true.
        - Only add plugins you trust: a plugin can do anything a program on your PC can do.
        """;
}
