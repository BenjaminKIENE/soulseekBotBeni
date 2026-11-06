//! Application de bureau PlaylistFetcher : lance l'API .NET (sidecar), attend qu'elle réponde,
//! puis affiche son interface. L'API est arrêtée à la fermeture de l'application.

use std::io::{Read, Write};
use std::net::{SocketAddr, TcpStream};
use std::sync::Mutex;
use std::time::Duration;

use tauri::{Manager, RunEvent, Url};
use tauri_plugin_shell::process::CommandChild;
use tauri_plugin_shell::ShellExt;

/// Adresse imposée par la redirect URI Spotify (http://127.0.0.1:5543/callback).
const API_ADDRESS: &str = "127.0.0.1:5543";
const API_URL: &str = "http://127.0.0.1:5543";
const SIDECAR: &str = "PlaylistFetcher.Api";
const STARTUP_ATTEMPTS: u32 = 120;
const STARTUP_INTERVAL: Duration = Duration::from_millis(500);

/// Processus de l'API lancé par l'application (absent si une API tournait déjà).
struct Backend(Mutex<Option<CommandChild>>);

pub fn run() {
    tauri::Builder::default()
        .plugin(tauri_plugin_shell::init())
        .manage(Backend(Mutex::new(None)))
        .setup(|app| {
            if !api_is_healthy() {
                start_backend(app)?;
            }

            let window = app
                .get_webview_window("main")
                .expect("fenêtre principale absente de tauri.conf.json");
            std::thread::spawn(move || {
                for _ in 0..STARTUP_ATTEMPTS {
                    if api_is_healthy() {
                        let _ = window.navigate(Url::parse(API_URL).expect("URL de l'API invalide"));
                        return;
                    }
                    std::thread::sleep(STARTUP_INTERVAL);
                }
                let _ = window.eval(
                    "showError(\"L'API n'a pas démarré. Le port 5543 est peut-être déjà utilisé par un autre programme.\")",
                );
            });
            Ok(())
        })
        .build(tauri::generate_context!())
        .expect("impossible de construire l'application")
        .run(|app, event| {
            if let RunEvent::Exit = event {
                if let Some(child) = app.state::<Backend>().0.lock().unwrap().take() {
                    let _ = child.kill();
                }
            }
        });
}

/// Lance l'API avec le front compilé livré en ressource (`wwwroot`).
fn start_backend(app: &tauri::App) -> Result<(), Box<dyn std::error::Error>> {
    let webroot = app.path().resource_dir()?.join("wwwroot");
    // ASP.NET n'aime pas le préfixe « \\?\ » des chemins étendus Windows.
    let webroot = webroot.to_string_lossy().trim_start_matches(r"\\?\").to_string();

    // yt-dlp et ffmpeg livrés avec l'application passent avant ceux du PATH de l'utilisateur.
    let tools = app.path().resource_dir()?.join("tools");
    let tools = tools.to_string_lossy().trim_start_matches(r"\\?\").to_string();
    let path = format!("{tools};{}", std::env::var("PATH").unwrap_or_default());

    let (mut events, child) = app
        .shell()
        .sidecar(SIDECAR)?
        .env("PATH", path)
        .args(["--urls", API_URL, "--webroot", &webroot])
        .spawn()?;

    // Lire la sortie en continu : un tuyau plein bloquerait l'API.
    tauri::async_runtime::spawn(async move { while events.recv().await.is_some() {} });

    app.state::<Backend>().0.lock().unwrap().replace(child);
    Ok(())
}

/// GET /api/health en HTTP brut : évite une dépendance HTTP pour un simple test de disponibilité.
fn api_is_healthy() -> bool {
    let address: SocketAddr = API_ADDRESS.parse().expect("adresse de l'API invalide");
    let Ok(mut stream) = TcpStream::connect_timeout(&address, Duration::from_millis(300)) else {
        return false;
    };
    let _ = stream.set_read_timeout(Some(Duration::from_secs(2)));
    let request = "GET /api/health HTTP/1.1\r\nHost: 127.0.0.1\r\nConnection: close\r\n\r\n";
    if stream.write_all(request.as_bytes()).is_err() {
        return false;
    }
    let mut response = String::new();
    let _ = stream.read_to_string(&mut response);
    response.starts_with("HTTP/1.1 200")
}
