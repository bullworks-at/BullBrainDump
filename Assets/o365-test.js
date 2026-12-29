// Läuft in der angemeldeten SharePoint-Seite (siehe Views/O365Window.cs) und benutzt nur deren REST-Schnittstelle.
// job.action: user = wer ist angemeldet, list = Liste mit Zeilen anlegen, file = Datei hochladen. Antwort über postMessage.
async (job) => {
  const send = (answer) => chrome.webview.postMessage(JSON.stringify({ id: job.id, ...answer }));
  const json = "application/json;odata=nometadata";
  let step = "Anmeldung prüfen", digest = "", made = "";

  const call = async (path, body, type = json) => {
    const headers = { Accept: json };
    if (body !== undefined) Object.assign(headers, { "Content-Type": type, "X-RequestDigest": digest });
    const response = await fetch(job.site + "/_api/" + path, { method: body === undefined ? "GET" : "POST", credentials: "same-origin", headers, body });
    const text = await response.text();
    if (!response.ok) {
      let message = "";
      try {
        const error = JSON.parse(text), detail = (error["odata.error"] ?? error.error).message;
        message = detail.value ?? detail;
      } catch { /* keine lesbare Fehlermeldung */ }
      throw new Error(message || "HTTP " + response.status);
    }
    return text ? JSON.parse(text) : {};
  };
  const quoted = (text) => encodeURIComponent(text.replace(/'/g, "''"));
  const link = (path) => location.origin + path.split("/").map(encodeURIComponent).join("/");

  try {
    const user = await call("web/currentuser?$select=Title,Email");
    if (job.action === "user") return send({ ok: true, user: user.Email || user.Title });
    digest = (await call("contextinfo", "")).FormDigestValue;

    if (job.action === "list") {
      step = "Liste anlegen";
      const list = await call("web/lists", JSON.stringify({ Title: job.name, BaseTemplate: 100 }));
      made = "Die Liste „" + job.name + "“ ist schon angelegt, aber unvollständig.";
      const address = "web/lists(guid'" + list.Id + "')";
      step = "Spalten anlegen";
      for (const schema of job.fields) // 8: Name wie angegeben, 16: auch in der Standardansicht zeigen
        await call(address + "/fields/createfieldasxml", JSON.stringify({ parameters: { SchemaXml: schema, Options: 24 } }));
      step = "Zeilen eintragen";
      for (const row of job.rows) await call(address + "/items", JSON.stringify(row));
      const shown = await call(address + "?$select=DefaultViewUrl");
      return send({ ok: true, url: link(shown.DefaultViewUrl) });
    }

    step = "Dokumentenbibliothek suchen";
    const root = "$select=Title,RootFolder/ServerRelativeUrl&$expand=RootFolder";
    const libraries = (await call("web/lists?$filter=BaseTemplate eq 101 and Hidden eq false&" + root)).value;
    const wanted = job.folder.toLowerCase() + "/";
    const library = libraries.find((l) => wanted.startsWith(l.RootFolder.ServerRelativeUrl.toLowerCase() + "/"))
      ?? await call("web/DefaultDocumentLibrary?" + root);
    step = "Datei anlegen";
    const bytes = Uint8Array.from(atob(job.content), (c) => c.charCodeAt(0));
    const file = await call("web/GetFolderByServerRelativePath(decodedurl='" + quoted(library.RootFolder.ServerRelativeUrl) + "')/Files/AddUsingPath(decodedurl='"
      + quoted(job.name) + "',overwrite=false)", bytes, "application/octet-stream");
    send({ ok: true, url: link(file.ServerRelativeUrl) + "?web=1", library: library.Title });
  } catch (error) {
    send({ ok: false, error: step + ": " + error.message + (made ? "\n" + made : "") });
  }
}
