"use client";

import { Auth0Provider } from "@auth0/auth0-react";
import type { AppState } from "@auth0/auth0-react";
import { authConfig, allowedAuthOrigins, authRedirectUri, safeAuthReturnPath } from "../lib/auth-config";

export default function AuthProvider({ children }: { children: React.ReactNode }) {
  const origin = typeof window !== "undefined" && allowedAuthOrigins.includes(window.location.origin)
    ? window.location.origin : authConfig.productionOrigin;

  function onRedirectCallback(appState?: AppState) {
    const target = safeAuthReturnPath(appState?.returnTo, window.location.origin);
    window.history.replaceState({}, document.title, target);
  }

  return <Auth0Provider
    domain={authConfig.domain}
    clientId={authConfig.clientId}
    authorizationParams={{ redirect_uri: authRedirectUri(origin), scope: "openid profile email", ui_locales: "es" }}
    cacheLocation="memory"
    useRefreshTokens={false}
    httpTimeoutInSeconds={10}
    onRedirectCallback={onRedirectCallback}
  >{children}</Auth0Provider>;
}
