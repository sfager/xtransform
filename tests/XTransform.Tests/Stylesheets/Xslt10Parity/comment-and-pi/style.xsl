<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="/"><r><xsl:copy-of select="library/book[1]/@*"/><xsl:comment> count: <xsl:value-of select="count(//book)"/> </xsl:comment><xsl:processing-instruction name="target">data="1"</xsl:processing-instruction><xsl:copy-of select="library/note/node()"/></r></xsl:template>
</xsl:stylesheet>
