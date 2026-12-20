import { HubConnectionBuilder } from "@microsoft/signalr";

const API_URL = import.meta.env.VITE_API_URL ?? "";

const connection = new HubConnectionBuilder()
  .withUrl(`${API_URL}/gamehub`, {
    withCredentials: true,
    accessTokenFactory: async () => {
      const res = await fetch("/api/hub-token", {
        credentials: "include",
        cache: "no-store",
      });
      if (!res.ok) return "";
      const data = await res.json();
      return data.token ?? "";
    },
  })
  .withAutomaticReconnect()
  .build();

export default connection;
