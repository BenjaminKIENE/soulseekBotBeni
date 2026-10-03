// Pas de console en plus de la fenêtre, en version publiée.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    playlist_fetcher_lib::run()
}
