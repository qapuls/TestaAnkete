import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.io.IOException;
import java.util.ArrayList;
import java.util.List;

public class conf {
    public static void main(String[] args) throws IOException {
        Path csvFails = args.length > 0 ? Paths.get(args[0]) : Paths.get("fails.csv");
        List<String> rindas = Files.readAllLines(csvFails, StandardCharsets.UTF_8);

        for (int i = 0; i < rindas.size(); i++) {
            String rinda = rindas.get(i);
            if (i == 0 && rinda.startsWith("\uFEFF")) {
                rinda = rinda.substring(1);
            }
            if (rinda.trim().isEmpty()) {
                continue;
            }

            List<String> kolonnas;
            try {
                kolonnas = parseCsvRow(rinda);
            } catch (IllegalArgumentException ex) {
                System.err.printf("Rindā %d ir nederīgs CSV: %s%n", i + 1, ex.getMessage());
                continue;
            }
            if (kolonnas.size() != 5) {
                System.out.printf("Rindā %d atrastas %d kolonnas (vajag tieši 5).%n", i + 1, kolonnas.size());
                continue;
            }

            String jautajums = kolonnas.get(0).trim();
            String variantsA = kolonnas.get(1).trim();
            String variantsB = kolonnas.get(2).trim();
            String variantsC = kolonnas.get(3).trim();
            String variantsD = kolonnas.get(4).trim();

            System.out.println(jautajums);
            System.out.println("A: " + variantsA);
            System.out.println("B: " + variantsB);
            System.out.println("C: " + variantsC);
            System.out.println("D: " + variantsD);
            System.out.println();
        }
    }

    private static List<String> parseCsvRow(String row) {
        List<String> columns = new ArrayList<>();
        StringBuilder column = new StringBuilder();
        boolean insideQuotes = false;
        boolean afterClosingQuote = false;

        for (int i = 0; i < row.length(); i++) {
            char current = row.charAt(i);
            if (insideQuotes) {
                if (current == '"' && i + 1 < row.length() && row.charAt(i + 1) == '"') {
                    column.append('"');
                    i++;
                } else if (current == '"') {
                    insideQuotes = false;
                    afterClosingQuote = true;
                } else {
                    column.append(current);
                }
            } else if (afterClosingQuote) {
                if (current == ',') {
                    columns.add(column.toString());
                    column.setLength(0);
                    afterClosingQuote = false;
                } else if (!Character.isWhitespace(current)) {
                    throw new IllegalArgumentException("pēc aizverošajām pēdiņām gaidīts komats");
                }
            } else if (current == ',') {
                columns.add(column.toString());
                column.setLength(0);
            } else if (current == '"') {
                if (column.toString().trim().isEmpty()) {
                    column.setLength(0);
                    insideQuotes = true;
                } else {
                    throw new IllegalArgumentException("pēdiņas neatļautā vietā");
                }
            } else {
                column.append(current);
            }
        }

        if (insideQuotes) {
            throw new IllegalArgumentException("neaizvērtas pēdiņas");
        }
        columns.add(column.toString());
        return columns;
    }
}
