namespace Nova.Services.Tools;

/// <summary>Példa pluginok. Az első indításkor a plugins\_examples mappába kerülnek; onnan másold ki azt, amelyik kell.</summary>
public static class PluginExamples
{
    public const string Readme = """
        NovaLLM plugins
        ===============

        Every folder in here with a plugin.json file is a plugin. A plugin gives the model one or more tools.
        After you add or change one, open Settings > Tools and press "Reload", then switch the new tools on.
        New plugins are always off until you switch them on.

        Examples are in the _examples folder (folders starting with _ are not loaded).
        To try one, copy its folder up into this folder.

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

    public static readonly (string Folder, (string File, string Text)[] Files)[] All =
    [
        ("weather", [("plugin.json", """
            {
              "name": "Weather",
              "description": "Current weather from wttr.in. No key needed.",
              "version": "1.0",
              "tools": [
                {
                  "name": "get_weather",
                  "title": "Weather",
                  "description": "Get the current weather for a city: condition, temperature, wind and humidity. Use it when the user asks about the weather.",
                  "parameters": {
                    "type": "object",
                    "properties": { "city": { "type": "string", "description": "City name in English, for example Budapest" } },
                    "required": ["city"]
                  },
                  "http": { "method": "GET", "url": "https://wttr.in/{city}?format=%l:+%C,+%t+(feels+like+%f),+wind+%w,+humidity+%h&m" }
                }
              ]
            }
            """)]),
        ("wikipedia", [("plugin.json", """
            {
              "name": "Wikipedia",
              "description": "Short summaries from Wikipedia.",
              "version": "1.0",
              "tools": [
                {
                  "name": "wikipedia_summary",
                  "title": "Wikipedia",
                  "description": "Get the short summary of a Wikipedia article. Use the exact article title, for example Black hole.",
                  "parameters": {
                    "type": "object",
                    "properties": {
                      "title": { "type": "string", "description": "The article title" },
                      "language": { "type": "string", "description": "Wikipedia language code, for example en or hu" }
                    },
                    "required": ["title", "language"]
                  },
                  "http": { "method": "GET", "url": "https://{language}.wikipedia.org/api/rest_v1/page/summary/{title}" }
                }
              ]
            }
            """)]),
        ("word-count", [("plugin.json", """
            {
              "name": "Word count",
              "description": "Example of a command plugin. Needs Python.",
              "version": "1.0",
              "tools": [
                {
                  "name": "count_words",
                  "title": "Word counter",
                  "description": "Count the words, characters and lines of a text exactly.",
                  "parameters": {
                    "type": "object",
                    "properties": { "text": { "type": "string", "description": "The text to count" } },
                    "required": ["text"]
                  },
                  "command": { "run": "python", "args": ["count.py"], "timeout": 10 }
                }
              ]
            }
            """), ("count.py", """
            # A NovaLLM a modell által adott értékeket JSON-ként küldi a bemenetre.
            import json, sys
            args = json.load(sys.stdin)
            text = args.get("text", "")
            print(f"{len(text.split())} words, {len(text)} characters, {len(text.splitlines()) or 1} lines")
            """)]),
        ("home-assistant", [("plugin.json", """
            {
              "name": "Home Assistant",
              "description": "Switch lights and devices. Set the HA_TOKEN environment variable to a long-lived access token, and change the address if yours is different.",
              "version": "1.0",
              "tools": [
                {
                  "name": "home_state",
                  "title": "Home: read a device",
                  "description": "Read the current state of one Home Assistant entity, for example light.kitchen or sensor.living_room_temperature.",
                  "parameters": {
                    "type": "object",
                    "properties": { "entity_id": { "type": "string", "description": "The entity id" } },
                    "required": ["entity_id"]
                  },
                  "http": {
                    "method": "GET",
                    "url": "http://homeassistant.local:8123/api/states/{entity_id}",
                    "headers": { "Authorization": "Bearer {env_HA_TOKEN}" }
                  }
                },
                {
                  "name": "home_action",
                  "title": "Home: switch a device",
                  "description": "Call a Home Assistant service, for example domain light and service turn_on for entity light.kitchen.",
                  "parameters": {
                    "type": "object",
                    "properties": {
                      "domain": { "type": "string", "description": "For example light, switch, climate" },
                      "service": { "type": "string", "description": "For example turn_on, turn_off, toggle" },
                      "entity_id": { "type": "string", "description": "The entity id" }
                    },
                    "required": ["domain", "service", "entity_id"]
                  },
                  "http": {
                    "method": "POST",
                    "url": "http://homeassistant.local:8123/api/services/{domain}/{service}",
                    "headers": { "Authorization": "Bearer {env_HA_TOKEN}" },
                    "body": "{\"entity_id\": \"{entity_id}\"}"
                  }
                }
              ]
            }
            """)])
    ];
}
