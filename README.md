# NativeUI

An open-source, cross-platform .NET 10 UI framework with declarative XAML, compile-time CSS styling, reactive MVVM bindings, Flexbox/Grid layout, and platform-native hosting.

## Architecture

NativeUI shares one C# control model (`UIElement`, `View`, `Control`), layout model, and binding engine across targets while rendering through each platform's native stack:

| Target | Rendering & Layout | Interop & Hosting |
| :--- | :--- | :--- |
| **macOS** (`NativeUI.Controls.MacOS`) | Shared **SkiaSharp + HarfBuzz** rendering (`NativeUI.Graphics.Skia`) and shared CSS layout (`NativeUI.Core`) | AppKit `Window`, native DPI/input/clipboard/accessibility, and native text input controls |
| **Web** (`NativeUI.Controls.Web`) | Real browser **HTML DOM** elements (`<div>`, `<span>`, `<button>`, `<input>`) styled with native browser CSS | C# Virtual DOM & reconciler bridged to the browser via `JSObject` and `[JSImport]` on .NET WebAssembly (no JS Virtual DOM) |
| **Web SSR** (`NativeUI.Controls.Web.Server`) | Server-rendered HTML + serialized hydration state | Pairs with `NativeUI.Controls.Web` for client hydration |

### Key Design Principles

- **Compile-time XAML and CSS:** `NativeUI.Xaml.Compiler` and `NativeUI.Css.Compiler` validate and emit C# (and scoped browser CSS) at build time rather than parsing views or stylesheets at runtime.
- **Incremental Updates:** Observable bindings (`INotifyPropertyChanged`, `INotifyCollectionChanged`, `ICommand`) update only affected properties and controls.
- **Data & Control Templating:** Supports `DataTemplate` / `DataTemplate<T>` for data items and `Control.BuildTemplate()` + `::part(...)` for reusable controls. See [Templating Guide](docs/templating.md).

### Threading & Dispatching (`IDispatcher`)

All UI tree mutations, bindings, and DOM updates must run on the UI thread. ViewModels can inject `IDispatcher` (using `Dispatcher.UIThread` or `Application.Current.Dispatcher`) with `CheckAccess()`, `VerifyAccess()`, `Invoke(Action)`, `InvokeAsync(Action)`, and `Post(Action)`:

- **macOS (`MacOSDispatcher`):** Marshals background-thread work onto the AppKit main queue (`dispatch_sync_f` / `dispatch_async_f`).
- **Web (`WebDispatcher`):**
  - **Default (single-threaded WebAssembly):** Runs on the single browser UI thread. Async I/O (`HttpClient` / `fetch`, `Task.Delay`) is non-blocking via the browser event loop and resumes on the UI thread; `new Thread(...)` throws `PlatformNotSupportedException`.
  - **Multithreaded WebAssembly (`<WasmEnableThreads>true</WasmEnableThreads>`):** Enables .NET Web Worker threads (requires `Cross-Origin-Opener-Policy: same-origin` and `Cross-Origin-Embedder-Policy: require-corp` HTTP headers). `WebDispatcher` marshals worker-thread calls back to the browser UI thread's `SynchronizationContext`.

---

## Quick Start (External Apps)

Install the project template and create a new NativeUI app:

```bash
dotnet new install NativeUI.Templates
dotnet new nativeui-app -n MyApp
```

---

## Building & Running in This Repository

### Build the Solution

```bash
dotnet build NativeUI.slnx
```

### Run Samples

- **macOS Desktop Sample:**
  ```bash
  dotnet run --project samples/NativeUI.Sample.MacOS/NativeUI.Sample.MacOS.csproj
  ```
- **WebAssembly Sample:**
  ```bash
  dotnet run --project samples/NativeUI.Sample.Web/NativeUI.Sample.Web.csproj
  ```
- **Web SSR + Hydration Sample:**
  ```bash
  dotnet run --project samples/NativeUI.Sample.Web.Server/NativeUI.Sample.Web.Server.csproj
  ```

### Run Tests

Each test project runs as a standalone console suite:

```bash
dotnet run --project tests/NativeUI.Core.Tests/NativeUI.Core.Tests.csproj
dotnet run --project tests/NativeUI.Controls.Tests/NativeUI.Controls.Tests.csproj
dotnet run --project tests/NativeUI.Controls.Web.Tests/NativeUI.Controls.Web.Tests.csproj
dotnet run --project tests/NativeUI.Controls.Web.Server.Tests/NativeUI.Controls.Web.Server.csproj
dotnet run --project tests/NativeUI.Css.Compiler.Tests/NativeUI.Css.Compiler.Tests.csproj
dotnet run --project tests/NativeUI.Xaml.Compiler.Tests/NativeUI.Xaml.Compiler.Tests.csproj
```

### Run Benchmarks

- **Desktop (BenchmarkDotNet):**
  ```bash
  dotnet run -c Release --project benchmarks/NativeUI.Benchmarks/NativeUI.Benchmarks.csproj -- --filter '*DomBenchmarks*'
  ```
- **Browser WebAssembly:**
  ```bash
  dotnet publish -c Release benchmarks/NativeUI.Benchmarks.Web/NativeUI.Benchmarks.Web.csproj -o benchmarks/NativeUI.Benchmarks.Web/bin/publish
  ```
  Serve `benchmarks/NativeUI.Benchmarks.Web/bin/publish/wwwroot` over HTTP and open `index.html` in a browser.

---

## Repository Structure

```text
NativeUI.slnx
├── src/
│   ├── NativeUI.Core/                # Contracts, bindings, observables, layout engine, Unicode text
│   ├── NativeUI.Controls/            # Shared UIElement, View, Control, and built-in controls
│   ├── NativeUI.Css/                 # Runtime CSS model and stylesheet types
│   ├── NativeUI.Css.Compiler/        # Compile-time CSS parser, validator, and emitter
│   ├── NativeUI.Xaml/                # XAML runtime support and attributes
│   ├── NativeUI.Xaml.Compiler/       # Compile-time XAML parser, validator, and emitter
│   ├── NativeUI.Web.Compiler/        # Compile-time Web interop/hydration code generation
│   ├── NativeUI.Markdown/            # Markdown runtime types
│   ├── NativeUI.Markdown.Compiler/   # Compile-time Markdown support
│   ├── NativeUI.Graphics/            # Platform-agnostic visual tree renderer
│   ├── NativeUI.Graphics.Skia/       # SkiaSharp + HarfBuzz desktop drawing and text shaping
│   ├── NativeUI.Graphics3D/          # 3D scene types, lights, sky, and renderer
│   ├── NativeUI.Controls.MacOS/      # macOS (AppKit) Window, host, and native text input
│   ├── NativeUI.Controls.Web/        # WebAssembly HTML DOM peers, HtmlDomRoot, and WebGPU/Canvas
│   ├── NativeUI.Controls.Web.Server/ # Server-side HTML rendering and hydration state
│   ├── NativeUI.DevTools/            # Desktop Skia diagnostic overlays
│   └── NativeUI.Build/               # MSBuild targets and integration
├── samples/
│   ├── NativeUI.Sample.Shared/       # Shared XAML, CSS, assets, and ViewModels
│   ├── NativeUI.Sample.MacOS/
│   ├── NativeUI.Sample.Web/
│   ├── NativeUI.Sample.Web.Server/
│   └── HelloWorld.Web/
├── tests/                            # Core, Controls, Web, Web.Server, CSS, and XAML test suites
├── benchmarks/                       # Desktop (BenchmarkDotNet) and Browser WASM benchmarks
└── docs/
    └── templating.md                 # DataTemplate and Control templating guide
```

---

## Documentation

- [Templating Guide](docs/templating.md) — Data templates (`DataTemplate`, `DataTemplate<T>`) and `Control` template parts (`BuildTemplate`, `DefinePart`, `::part()`).
