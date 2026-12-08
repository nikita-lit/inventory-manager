import {dotnet} from './_framework/dotnet.js'

const is_browser = typeof window != "undefined";
if (!is_browser) throw new Error(`Expected to be running in a browser`);

globalThis.inventoryPreferences = {
    readPreference(key) {
        try {
            return localStorage.getItem((key === "appearance" ? "inventory-manager.theme" : "inventory-manager." + key));
        } catch {
            return null;
        }
    },
    savePreference(key, value) {
        try {
            localStorage.setItem((key === "appearance" ? "inventory-manager.theme" : "inventory-manager." + key), value);
            return true;
        } catch {
            return false;
        }
    }
};

globalThis.downloadInventoryPdf = (fileName, bytes) => {
    const url = URL.createObjectURL(new Blob([new Uint8Array(bytes)], { type: "application/pdf" }));
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = fileName;
    document.body.append(anchor);
    anchor.click();
    anchor.remove();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
};

const dotnetRuntime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

const config = dotnetRuntime.getConfig();

await dotnetRuntime.runMain(config.mainAssemblyName, [globalThis.location.href]);
