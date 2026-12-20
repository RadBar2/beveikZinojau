import { HubConnectionBuilder } from "@microsoft/signalr";

const API_URL = import.meta.env.VITE_API_URL ?? "";

const connection = new HubConnectionBuilder()
  .withUrl(`${API_URL}/gamehub`, {
    withCredentials: true,
  })
  .withAutomaticReconnect()
  .build();

export default connection