import { icons } from "./icons.js";

const kinds = {
  fileImage: "jpg jpeg png gif webp tif tiff avif svg heic heif bmp ico raw cr2 nef dng psd",
  fileVideo: "mp4 m4v mov mkv webm avi wmv mpg mpeg 3gp",
  fileAudio: "mp3 m4a m4b aac flac ogg oga opus wma aif aiff wav ape wv mid midi",
  fileArchive: "zip 7z rar tar gz tgz bz2 xz zst iso dmg",
  fileCode: "html htm css scss js mjs ts tsx jsx vue cs csproj fs vb java kt go rs py rb php pl lua c h cpp hpp swift dart sh bash ps1 bat sql graphql proto json xml yaml yml toml ini",
  fileSheet: "xlsx xls xlsm ods ots csv tsv numbers",
  fileSlides: "pptx ppt odp otp key",
  fileText: "txt md log pdf docx doc odt ott rtf tex epub pages",
};

const byExtension = new Map(Object.entries(kinds).flatMap(([kind, extensions]) => extensions.split(" ").map(e => [e, icons[kind]])));

/** The icon path for a file by its name's extension: a page with a sign of its kind, or a plain page. */
export function fileTypeIcon(name) {
  const dot = name.lastIndexOf(".");
  return (dot > 0 && byExtension.get(name.slice(dot + 1).toLowerCase())) || icons.file;
}
