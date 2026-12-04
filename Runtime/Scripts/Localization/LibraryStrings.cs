using System;
using System.Collections.Generic;

namespace AugustoLib.Localization
{
    /// <summary>
    /// Built-in texts for every key the library uses (options menu, dialogs, rebinding). <see cref="Localizer"/> uses
    /// them as the last fallback, so the default UI reads correctly before a project has any localization files. The
    /// Localization window can copy them into the project's files to translate or edit them.
    /// </summary>
    public static class LibraryStrings
    {
        public static readonly Dictionary<string, Dictionary<string, string>> Tables = new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = new()
            {
                ["language.name"] = "English",
                ["ui.confirm"] = "Confirm",
                ["ui.cancel"] = "Cancel",
                ["ui.back"] = "Back",
                ["ui.ok"] = "OK",
                ["ui.yes"] = "Yes",
                ["ui.no"] = "No",
                ["ui.on"] = "On",
                ["ui.off"] = "Off",
                ["ui.reset"] = "Reset",
                ["ui.rebind.waiting"] = "Press a key...",
                ["loading.default"] = "Loading...",
                ["settings.title"] = "Options",
                ["settings.apply"] = "Apply",
                ["settings.discard"] = "Discard",
                ["settings.saved"] = "Settings saved",
                ["settings.tab.audio"] = "Audio",
                ["settings.tab.display"] = "Display",
                ["settings.tab.graphics"] = "Graphics",
                ["settings.tab.language"] = "Language",
                ["settings.tab.controls"] = "Controls",
                ["settings.unsaved.title"] = "Unsaved changes",
                ["settings.unsaved.message"] = "Apply your changes before leaving?",
                ["settings.reset.title"] = "Reset to defaults",
                ["settings.reset.message"] = "Restore the default values for this page?",
                ["settings.reset.confirm"] = "Reset",
                ["settings.display.keep.title"] = "Keep these display settings?",
                ["settings.display.keep.message"] = "The previous settings will be restored automatically.",
                ["settings.display.keep.confirm"] = "Keep",
                ["settings.display.keep.revert"] = "Revert",
                ["settings.audio.master"] = "Master volume",
                ["settings.audio.music"] = "Music",
                ["settings.audio.sfx"] = "Sound effects",
                ["settings.audio.ambience"] = "Ambience",
                ["settings.display.resolution"] = "Resolution",
                ["settings.display.windowMode"] = "Window mode",
                ["settings.display.windowMode.exclusive"] = "Fullscreen",
                ["settings.display.windowMode.borderless"] = "Borderless",
                ["settings.display.windowMode.windowed"] = "Windowed",
                ["settings.display.vsync"] = "V-Sync",
                ["settings.display.frameRateLimit"] = "Frame rate limit",
                ["settings.display.frameRateLimit.unlimited"] = "Unlimited",
                ["settings.graphics.quality"] = "Quality",
                ["settings.graphics.quality.very_low"] = "Very low",
                ["settings.graphics.quality.low"] = "Low",
                ["settings.graphics.quality.medium"] = "Medium",
                ["settings.graphics.quality.high"] = "High",
                ["settings.graphics.quality.very_high"] = "Very high",
                ["settings.graphics.quality.ultra"] = "Ultra",
                ["settings.language"] = "Language",
                ["settings.controls.bindings"] = "Key bindings",
                ["settings.controls.mouseSensitivity"] = "Mouse sensitivity",
                ["settings.controls.gamepadSensitivity"] = "Gamepad sensitivity",
                ["settings.controls.invertY"] = "Invert Y axis",
                ["settings.controls.vibration"] = "Vibration",
                ["settings.controls.keyboard"] = "Keyboard / Mouse",
                ["settings.controls.gamepad"] = "Gamepad",
                ["settings.controls.resetAll"] = "Reset all bindings",
            },
            ["pt-BR"] = new()
            {
                ["language.name"] = "Português (Brasil)",
                ["ui.confirm"] = "Confirmar",
                ["ui.cancel"] = "Cancelar",
                ["ui.back"] = "Voltar",
                ["ui.ok"] = "OK",
                ["ui.yes"] = "Sim",
                ["ui.no"] = "Não",
                ["ui.on"] = "Ligado",
                ["ui.off"] = "Desligado",
                ["ui.reset"] = "Restaurar",
                ["ui.rebind.waiting"] = "Pressione uma tecla...",
                ["loading.default"] = "Carregando...",
                ["settings.title"] = "Opções",
                ["settings.apply"] = "Aplicar",
                ["settings.discard"] = "Descartar",
                ["settings.saved"] = "Configurações salvas",
                ["settings.tab.audio"] = "Áudio",
                ["settings.tab.display"] = "Tela",
                ["settings.tab.graphics"] = "Gráficos",
                ["settings.tab.language"] = "Idioma",
                ["settings.tab.controls"] = "Controles",
                ["settings.unsaved.title"] = "Alterações não salvas",
                ["settings.unsaved.message"] = "Aplicar as alterações antes de sair?",
                ["settings.reset.title"] = "Restaurar padrões",
                ["settings.reset.message"] = "Restaurar os valores padrão desta página?",
                ["settings.reset.confirm"] = "Restaurar",
                ["settings.display.keep.title"] = "Manter estas configurações de tela?",
                ["settings.display.keep.message"] = "As configurações anteriores serão restauradas automaticamente.",
                ["settings.display.keep.confirm"] = "Manter",
                ["settings.display.keep.revert"] = "Reverter",
                ["settings.audio.master"] = "Volume geral",
                ["settings.audio.music"] = "Música",
                ["settings.audio.sfx"] = "Efeitos sonoros",
                ["settings.audio.ambience"] = "Ambiente",
                ["settings.display.resolution"] = "Resolução",
                ["settings.display.windowMode"] = "Modo de janela",
                ["settings.display.windowMode.exclusive"] = "Tela cheia",
                ["settings.display.windowMode.borderless"] = "Sem bordas",
                ["settings.display.windowMode.windowed"] = "Janela",
                ["settings.display.vsync"] = "V-Sync",
                ["settings.display.frameRateLimit"] = "Limite de FPS",
                ["settings.display.frameRateLimit.unlimited"] = "Ilimitado",
                ["settings.graphics.quality"] = "Qualidade",
                ["settings.graphics.quality.very_low"] = "Muito baixa",
                ["settings.graphics.quality.low"] = "Baixa",
                ["settings.graphics.quality.medium"] = "Média",
                ["settings.graphics.quality.high"] = "Alta",
                ["settings.graphics.quality.very_high"] = "Muito alta",
                ["settings.graphics.quality.ultra"] = "Ultra",
                ["settings.language"] = "Idioma",
                ["settings.controls.bindings"] = "Atalhos",
                ["settings.controls.mouseSensitivity"] = "Sensibilidade do mouse",
                ["settings.controls.gamepadSensitivity"] = "Sensibilidade do controle",
                ["settings.controls.invertY"] = "Inverter eixo Y",
                ["settings.controls.vibration"] = "Vibração",
                ["settings.controls.keyboard"] = "Teclado / Mouse",
                ["settings.controls.gamepad"] = "Controle",
                ["settings.controls.resetAll"] = "Restaurar todos os atalhos",
            },
        };

        /// <summary>Built-in text for <paramref name="key"/> in <paramref name="language"/> (or English).</summary>
        public static bool TryGet(string language, string key, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(key)) return false;
            if (!string.IsNullOrEmpty(language))
            {
                if (Tables.TryGetValue(language, out var table) && table.TryGetValue(key, out value)) return true;
                var baseCode = language.Split('-')[0];
                foreach (var pair in Tables)
                    if (pair.Key.StartsWith(baseCode, StringComparison.OrdinalIgnoreCase) && pair.Value.TryGetValue(key, out value)) return true;
            }
            return Tables["en"].TryGetValue(key, out value);
        }
    }
}
