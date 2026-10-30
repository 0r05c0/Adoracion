> Design rules for this migration live in [AGENTS.md](AGENTS.md). That file supersedes the MediatR, factory, and strategy list below.

Adoracion/
├── src/
│   ├── Adoracion.App/                 # UI layer (Avalonia 12)
│   │   ├── Views/                     # XAML Views
│   │   ├── ViewModels/                # ViewModels (CommunityToolkit.MVVM)
│   │   ├── Services/                  # UI‑level services (e.g., navigation, dialogs)
│   │   ├── Models/                    # UI‑specific models
│   │   └── App.axaml                  # Application entry point
│   ├── Adoracion.Core/                # Domain layer
│   │   ├── Entities/                  # Domain entities
│   │   ├── Interfaces/                # Repository & service contracts
│   │   ├── Services/                  # Business logic services
│   │   └── Exceptions/                # Custom domain exceptions
│   ├── Adoracion.Infrastructure/      # Infrastructure layer
│   │   ├── Data/                      # Repositories, DbContext, data providers
│   │   ├── Services/                  # External API implementations
│   │   └── DependencyInjection/       # DI container setup (Microsoft.Extensions.DependencyInjection)
│   └── Adoracion.Contracts/           # Shared DTOs, constants, enums
├── tests/
│   ├── Adoracion.Core.Tests/          # Unit tests for core domain
│   ├── Adoracion.IntegrationTests/    # Integration tests (data layer, services)
│   └── Adoracion.UITests/             # UI tests (Avalonia TestEngine)
├── Adoracion.sln
└── Directory.Build.props              # Centralized .NET version (net10.0) and common properties

### SOLID & Design Patterns Applied

- __SRP__ – Each class has a single responsibility (e.g., separate ViewModel, Service, Repository).
- __OCP__ – Extend functionality via new implementations of interfaces; core code remains unchanged.
- __LSP__ – All concrete services can replace their abstractions without breaking consumers.
- __ISP__ – Fine‑grained interfaces (e.g., `INavigationService`, `IDialogService`).
- __DIP__ – High‑level modules (ViewModels) depend on abstractions; DI container resolves concrete types.

__Key Patterns__

- __MVVM__ with CommunityToolkit.MVVM (ObservableObject, RelayCommand, IAsyncRelayCommand)
- __Repository__ for data access abstraction
- __Mediator__ (via `IMediator` from MediatR) for decoupled request/notification handling
- __Factory__ for ViewModel creation
- __Strategy__ for interchangeable behaviors (e.g., different authentication methods)

### Technology Stack

- __.NET 10__ (target framework `net10.0`)
- __Avalonia 12__ (UI framework)
- __CommunityToolkit.MVVM__ (MVVM toolkit)
- __Microsoft.Extensions.DependencyInjection__ (DI container)
- __MediatR__ (optional mediator implementation)
- __xUnit__ (unit testing)
- __FluentValidation__ (validation)
- __Avalonia.Testing__ (UI test utilities)
