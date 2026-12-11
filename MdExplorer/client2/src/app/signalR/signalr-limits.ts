/**
 * Il messaggio più grande che un canale SignalR del servizio accetta dal client: 1 MB, uguale a quello del servizio
 * (Hubs/SignalrLimits.cs, Startup: MaximumReceiveMessageSize). Oltre, il servizio chiude la connessione: il client lo
 * dice prima di mandare. 11/12/2026, da una diagnostica: «Connection closed with an error» su un messaggio di 38.000 caratteri.
 */
export const SIGNALR_MAXIMUM_MESSAGE_BYTES = 1024 * 1024;

/** Quanti byte occupa il testo sul canale (UTF-8). */
export function signalrMessageBytes(text: string): number {
  return new TextEncoder().encode(text).length;
}
